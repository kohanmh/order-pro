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
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Legacy;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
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
using OrderPro.Modules.Customers.Infrastructure.Inbox;
using OrderPro.Modules.Customers.Infrastructure.Integrations.Ordering;
using OrderPro.Modules.Customers.Infrastructure.Integrations.Pricing;
using OrderPro.Modules.Customers.Infrastructure.Stores;
using OrderPro.Modules.Identity.IntegrationEvents;
using Polly;
using Polly.Hedging;

namespace OrderPro.Modules.Customers.Infrastructure;

public static class DependencyInjection
{
    public const string ConsumerOutboxEnabledKey = "Customers:Messaging:UseConsumerOutbox";
    public const string UnifiedMessagingEnabledKey = "Customers:Messaging:Unified:Enabled";

    public static void ConfigureCustomersConsumers(
        IRegistrationConfigurator registrationConfigurator, string instanceId, bool useConsumerOutbox, bool useUnifiedMessaging = false,
        ModuleMessagingOptions? unifiedOptions = null)
    {
        if (useUnifiedMessaging)
        {
            registrationConfigurator.AddModuleEnvelopeConsumer<CustomersDbContext, ICustomersUnitOfWork>("customers", unifiedOptions);
            AddCustomersUnifiedConsumer<UserRegisteredIntegrationEvent>(registrationConfigurator, instanceId);
            AddCustomersUnifiedConsumer<CustomerMobileConfirmedIntegrationEvent>(registrationConfigurator, instanceId);
            return;
        }

        if (useConsumerOutbox)
        {
            if (registrationConfigurator is not IBusRegistrationConfigurator bus)
            {
                throw new InvalidOperationException("Customers Consumer Outbox must be configured on the existing bus registration.");
            }

            bus.ConfigureModuleConsumerOutbox<CustomersDbContext>();
            AddCustomersOutboxConsumer<UserRegisteredIntegrationEvent>(bus, instanceId);
            AddCustomersOutboxConsumer<CustomerMobileConfirmedIntegrationEvent>(bus, instanceId);
            return;
        }

        registrationConfigurator.AddConsumer<IntegrationEventConsumer<UserRegisteredIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<CustomerMobileConfirmedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
    }

    private static void AddCustomersOutboxConsumer<T>(IBusRegistrationConfigurator bus, string instanceId)
        where T : IntegrationEvent
    {
        bus.AddModuleInboxConsumer<CustomersDbContext, ICustomersUnitOfWork, T>(
            KebabCaseEndpointNameFormatter.Instance.Consumer<IntegrationEventConsumer<T>>(), instanceId);
    }

    private static void AddCustomersUnifiedConsumer<T>(IRegistrationConfigurator bus, string instanceId)
        where T : IntegrationEvent =>
        bus.AddModuleContractConsumer<CustomersDbContext, ICustomersUnitOfWork, T>(
            KebabCaseEndpointNameFormatter.Instance.Consumer<IntegrationEventConsumer<T>>(), instanceId);

    public static IServiceCollection AddCustomersInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient<IStoreAddressLookup, NeshanStoreAddressLookup>(
                client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Neshan:TimeoutSeconds", 5), 1, 60)))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();

        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;
        bool unifiedMessaging = configuration.GetValue<bool>(UnifiedMessagingEnabledKey);
        bool nativeConsumer = configuration.GetValue<bool>(ConsumerOutboxEnabledKey);
        ModuleOutboxOptions existingOutbox = configuration.GetSection("Customers:Messaging:TransactionalOutbox")
            .Get<ModuleOutboxOptions>() ?? new ModuleOutboxOptions();
        if (unifiedMessaging && (nativeConsumer || existingOutbox.Enabled))
        {
            throw new InvalidOperationException("Unified Customers messaging cannot run with a previous Outbox mode.");
        }

        services.AddSingleton(new CustomersMessagingMode(unifiedMessaging,
            configuration.GetValue("Customers:Messaging:Unified:ReadLegacyReceipts", true)));

        // EF Core - Write
        services.AddDbContext<CustomersDbContext>((sp, options) =>
        {
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Customers));
            if (unifiedMessaging)
            {
                options.AddModuleDomainOutbox<CustomersDbContext>(sp);
            }
            else
            {
                options.AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>());
            }
        });

        services.AddModuleCommandPersistence<CustomersDbContext, ICustomersUnitOfWork, CustomersUnitOfWork>();
        services.AddScoped<ModuleIdempotencyStore<CustomersDbContext>>();
        services.AddModuleTransactionalOutbox<CustomersWriteModule, CustomersDbContext>(existingOutbox);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(CustomersWriteModule),
            (_, _) => new DbConnectionFactory(databaseConnectionString));
        services.AddScoped<ICustomersBulkImportSession, CustomersBulkImportSession>();

        services.AddModuleReadPersistence<CustomersQueryModule>(
            configuration, "Customers", Schemas.Customers, typeof(CustomersDbContext).Assembly,
            scanRepositories: true,
            primaryConnectionName: "WriteDatabase",
            normalizedSearchParameters: [("Customers.GetVendorBranchAccessRequests", "StoreName")]);
        services.AddCustomersCommandRepositories();
        services.AddScoped<IStoreDelegationScope, VisitorStoreDelegationScope>();
        services.AddScoped<IActiveStoreCheckoutLease>(_ => new CheckoutStoreLease(databaseConnectionString));
        services.AddSingleton<IMyStorePostalInquiryStore, CachedMyStorePostalInquiryStore>();
        services.Configure<MyStorePostalInquiryOptions>(configuration.GetSection(MyStorePostalInquiryOptions.SectionName));
        services.AddSingleton<IMyStorePostalInquirySettings, MyStorePostalInquirySettings>();
        services.AddScoped<IStorePostalGeographyReader, StorePostalGeographyReader>();

        if (!nativeConsumer && !unifiedMessaging)
        {
            services.AddScoped<LegacyMessageProcessor<CustomersDbContext>>();
            services.Configure<InboxOptions>(configuration.GetSection("Customers:Inbox"));
            services.ConfigureOptions<ConfigureProcessInboxJob>();
        }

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
        bool consumerOutbox = configuration.GetValue<bool>(ConsumerOutboxEnabledKey);
        if (configuration.GetValue<bool>(UnifiedMessagingEnabledKey))
        {
            var routes = new ModuleMessagingRoutes("customers");
            routes.AddInboxHandler<UserRegisteredIntegrationEvent>(handlerAssembly, "identity", "customers.user-registered");
            routes.AddInboxHandler<CustomerMobileConfirmedIntegrationEvent>(handlerAssembly, "identity", "customers.mobile-confirmed");
            services.AddModuleMessaging<CustomersWriteModule, CustomersDbContext, ICustomersUnitOfWork>(
                routes, configuration.GetSection("Customers:Messaging:Unified").Get<ModuleMessagingOptions>() ?? new(),
                handlerAssembly);
            return;
        }

        services.AddModuleInbox<CustomersDbContext, ICustomersUnitOfWork>(handlerAssembly, consumerOutbox);
        if (consumerOutbox)
        {
            return;
        }

        Type[] integrationEventHandlers = services
            .Select(descriptor => descriptor.ServiceType)
            .Where(type => type.Assembly == handlerAssembly && type.IsAssignableTo(typeof(IIntegrationEventHandler)))
            .Distinct()
            .ToArray();

        foreach (Type integrationEventHandler in integrationEventHandlers)
        {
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

internal sealed record CustomersMessagingMode(bool Unified, bool ReadLegacyReceipts);
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context CustomersDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context CustomersDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef migrations script "20261130053713_EnforceUniqueStoreVendorBranchPerVendor" "20261201030939_CreateVendorBranchAccessRequest" --context CustomersDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj -o Database/Migrations/Customers_AddVendorBranchAccessRequest.sql
