using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Checkout;
using OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;
using OrderPro.Modules.Customers.Infrastructure.Customers.Authorization;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using OrderPro.Modules.Customers.Infrastructure.Geography;
using OrderPro.Modules.Customers.Infrastructure.Http;
using OrderPro.Modules.Customers.Infrastructure.Integrations.Ordering;
using OrderPro.Modules.Customers.Infrastructure.Integrations.Pricing;
using OrderPro.Modules.Customers.Infrastructure.Stores;
using OrderPro.Modules.Identity.IntegrationEvents;
using Polly;
using Polly.Hedging;

namespace OrderPro.Modules.Customers.Infrastructure;

public static class DependencyInjection
{
    public static ModuleMessagingOptions GetCustomersMessagingOptions(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        IConfigurationSection messaging = configuration.GetSection("Customers:Messaging");
        if (messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts"))
        {
            throw new InvalidOperationException("Customers requires Unified messaging. Retired messaging modes and legacy receipt reads cannot be enabled.");
        }

        return messaging.GetSection("Unified").Get<ModuleMessagingOptions>() ?? new();
    }

    public static void ConfigureCustomersConsumers(IRegistrationConfigurator registration, string instanceId, ModuleMessagingOptions options)
    {
        registration.AddModuleEnvelopeConsumer<CustomersDbContext, ICustomersUnitOfWork>("customers", options);
        registration.AddModuleContractConsumer<CustomersDbContext, ICustomersUnitOfWork, UserRegisteredIntegrationEvent>(
            "user-registered-integration-event", instanceId);
        registration.AddModuleContractConsumer<CustomersDbContext, ICustomersUnitOfWork, CustomerMobileConfirmedIntegrationEvent>(
            "customer-mobile-confirmed-integration-event", instanceId);
    }

    public static IServiceCollection AddCustomersInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        _ = GetCustomersMessagingOptions(configuration);
        services.AddHttpClient<IStoreAddressLookup, NeshanStoreAddressLookup>(
                client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Neshan:TimeoutSeconds", 5), 1, 60)))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();

        string databaseConnectionString = configuration.GetConnectionString("CustomersCommandDatabase")
            ?? throw new InvalidOperationException("The Customers command connection is not configured.");
        // EF Core - Write
        services.AddDbContext<CustomersDbContext>((sp, options) =>
        {
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Customers));
            options.AddModuleDomainOutbox<CustomersDbContext>(sp);
        });

        services.AddModuleCommandPersistence<CustomersDbContext, ICustomersUnitOfWork, CustomersUnitOfWork>();
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersWriteModule),
            (_, _) => new DbConnectionFactory(databaseConnectionString));
        services.AddScoped<ICustomersBulkImportSession, CustomersBulkImportSession>();

        services.AddModuleReadPersistence<CustomersQueryModule>(
            configuration, "Customers", Schemas.Customers, typeof(CustomersDbContext).Assembly,
            scanRepositories: true,
            primaryConnectionName: "CustomersPrimaryQueryDatabase",
            normalizedSearchParameters: [("Customers.GetVendorBranchAccessRequests", "StoreName")],
            requireDedicatedConnection: true,
            primaryQueries: ["Customers.GetCurrentCustomerAccess", "Customers.GetCurrentStores", "Customers.IsMember",
                "Customers.PostalProvinces", "Customers.PostalCities"]);
        services.AddCustomersCommandRepositories();
        services.AddScoped<IStoreDelegationScope, VisitorStoreDelegationScope>();
        services.AddScoped<IActiveStoreCheckoutLease>(_ => new CheckoutStoreLease(
            configuration.GetConnectionString("CustomersPrimaryQueryDatabase")
            ?? throw new InvalidOperationException("The Customers primary query connection is not configured.")));
        services.AddSingleton<IMyStorePostalInquiryStore, CachedMyStorePostalInquiryStore>();
        services.Configure<MyStorePostalInquiryOptions>(configuration.GetSection(MyStorePostalInquiryOptions.SectionName));
        services.AddSingleton<IMyStorePostalInquirySettings, MyStorePostalInquirySettings>();
        services.AddScoped<IStorePostalGeographyReader, StorePostalGeographyReader>();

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

        return services;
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

    public static void AddCustomersInboxHandlers(
        this IServiceCollection services, Assembly handlerAssembly, IConfiguration configuration)
    {
        var routes = new ModuleMessagingRoutes("customers");
        routes.AddInboxHandler<UserRegisteredIntegrationEvent>(handlerAssembly, "identity", "customers.user-registered");
        routes.AddInboxHandler<CustomerMobileConfirmedIntegrationEvent>(handlerAssembly, "identity", "customers.mobile-confirmed");
        services.AddModuleMessaging<CustomersWriteModule, CustomersDbContext, ICustomersUnitOfWork>(
            routes, GetCustomersMessagingOptions(configuration),
            handlerAssembly);
    }
}
