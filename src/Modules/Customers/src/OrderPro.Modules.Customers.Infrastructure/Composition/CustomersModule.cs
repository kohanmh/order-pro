using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Customers;
using OrderPro.Modules.Customers.Infrastructure.Geography.Cities;
using OrderPro.Modules.Customers.Infrastructure.Geography.Countries;
using OrderPro.Modules.Customers.Infrastructure.Geography.Provinces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Infrastructure.CustomerCategories;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Customers.Infrastructure.StoreCategories;
using OrderPro.Modules.Customers.Infrastructure.Stores;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using OrderPro.Modules.Customers.Application.Abstractions.Geography;
using OrderPro.Modules.Customers.Infrastructure.Geography;
using Polly;
using Polly.Hedging;
using MassTransit;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Infrastructure.Inbox;
using OrderPro.Modules.Identity.IntegrationEvents;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Customers.Application.Abstractions.Ordering;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;
using OrderPro.Modules.Customers.Infrastructure.Http;
using OrderPro.Modules.Customers.Infrastructure.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;
using OrderPro.Modules.Customers.Infrastructure.VendorBranchAccessRequests;
using OrderPro.Modules.Customers.Application.Abstractions.Stores;

namespace OrderPro.Modules.Customers.Infrastructure;

public static class CustomersModule
{
    public static IServiceCollection AddCustomersModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddIntegrationEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registrationConfigurator, string instanceId)
    {
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<UserRegisteredIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<CustomerMobileConfirmedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient<IStoreAddressLookup, NeshanStoreAddressLookup>(
                client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Neshan:TimeoutSeconds", 5), 1, 60)))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();

        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

        // EF Core - Write
        services.AddDbContext<CustomersDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Customers))
                        .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CustomersDbContext>());

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddModuleReadPersistence<CustomersReadModule>(
            configuration, "Customers", Schemas.Customers, typeof(CustomersModule).Assembly);
        services.AddScoped<ICityRepository, CityRepository>();
        services.AddScoped<IProvinceRepository, ProvinceRepository>();
        services.AddScoped<ICountryRepository, CountryRepository>();
        services.AddScoped<ICustomerCategoryRepository, CustomerCategoryRepository>();
        services.AddScoped<IStoreRepository, StoreRepository>();
        services.AddScoped<IStoreCategoryRepository, StoreCategoryRepository>();
        services.AddScoped<ICustomerMutationReceiptRepository, CustomerMutationReceiptRepository>();
        services.AddScoped<ICustomerAccessRepository, CustomerAccessRepository>();
        services.AddScoped<ICustomerApi, CustomerApi>();
        services.AddScoped<IVendorBranchAccessRequestRepository, VendorBranchAccessRequestRepository>();
        services.AddSingleton<IMyStorePostalInquiryStore, CachedMyStorePostalInquiryStore>();
        services.Configure<MyStorePostalInquiryOptions>(configuration.GetSection(MyStorePostalInquiryOptions.SectionName));
        services.AddSingleton<IMyStorePostalInquirySettings, MyStorePostalInquirySettings>();
        services.AddScoped<IStorePostalGeographyReader, StorePostalGeographyReader>();

        services.Configure<InboxOptions>(configuration.GetSection("Customers:Inbox"));
        services.ConfigureOptions<ConfigureProcessInboxJob>();

        //HttpClient
        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();

        services.AddHttpClient().ConfigureHttpClientDefaults(AddIdempotentRequestHedging);
        services.AddHttpClient<IPricingClient, PricingClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Customers:Vendors:BaseUrl"]!);
        }).AddHttpMessageHandler<AuthTokenHandler>();

        services.AddHttpClient<IOrderingMethodsClient, OrderingMethodsClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Customers:Ordering:BaseUrl"]!);
            client.Timeout = TimeSpan.FromSeconds(10);
        }).AddHttpMessageHandler<AuthTokenHandler>();
    }
    private static void AddIdempotentRequestHedging(IHttpClientBuilder builder)
    {
        builder.AddStandardHedgingHandler().Configure(static options =>
        {
            Func<HedgingPredicateArguments<HttpResponseMessage>, ValueTask<bool>> previous =
                options.Hedging.ShouldHandle;
            options.Hedging.ShouldHandle = arguments =>
            {
                HttpRequestMessage? request = arguments.Context.GetRequestMessage();
                if (request is not null
                    && request.Method != HttpMethod.Get
                    && request.Method != HttpMethod.Head)
                {
                    return ValueTask.FromResult(false);
                }

                return previous(arguments);
            };
        });
    }

    private static void AddIntegrationEventHandlers(this IServiceCollection services)
    {
        Type[] integrationEventHandlers = Presentation.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IIntegrationEventHandler)))
            .ToArray();

        foreach (Type integrationEventHandler in integrationEventHandlers)
        {
            services.TryAddScoped(integrationEventHandler);

            Type integrationEvent = integrationEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler =
                typeof(IdempotentIntegrationEventHandler<>).MakeGenericType(integrationEvent);

            services.Decorate(integrationEventHandler, closedIdempotentHandler);
        }
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context CustomersDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context CustomersDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef migrations script "20261130053713_EnforceUniqueStoreVendorBranchPerVendor" "20261201030939_CreateVendorBranchAccessRequest" --context CustomersDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj -o Database/Migrations/Customers_AddVendorBranchAccessRequest.sql
