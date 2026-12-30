using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.CartCache;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Delivery;
using OrderPro.Modules.Ordering.Infrastructure.Http;
using OrderPro.Modules.Ordering.Infrastructure.Methods;
using OrderPro.Modules.Ordering.Infrastructure.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Outbox;
using OrderPro.Modules.Ordering.Infrastructure.Proofs;
using OrderPro.Modules.Ordering.Infrastructure.Returns;
using OrderPro.Modules.Ordering.Infrastructure.Routing;
using OrderPro.Modules.Ordering.Infrastructure.Settlements;
using OrderPro.Modules.Ordering.Infrastructure.Shipments;
using OrderPro.Modules.Ordering.Infrastructure.VendorOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using MassTransit;
using OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;
using OrderPro.Modules.Ordering.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Ordering.Infrastructure.PublicApi;

namespace OrderPro.Modules.Ordering.Infrastructure;

public static class OrderingModule
{
    public static IServiceCollection AddOrderingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDomainEventHandlers();
        services.AddIntegrationEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(string redisConnectionString)
    {
        return (registration, instanceId) =>
        {
            registration
                .AddSagaStateMachine<PlaceOrderSaga, PlaceOrderSagaState>()
                .Endpoint(c => c.InstanceId = instanceId)
                .RedisRepository(redisConnectionString);

            registration.AddConsumer<IntegrationEventConsumer<OrderCancellationRequestedIntegrationEvent>>();
            registration.AddConsumer<IntegrationEventConsumer<OrderCompletionRequestedIntegrationEvent>>();
            registration.AddConsumer<IntegrationEventConsumer<OrderPro.Modules.Inventory.IntegrationEvents.DistributorOrderAcceptedIntegrationEvent>>();
            registration.AddConsumer<IntegrationEventConsumer<OrderPro.Modules.Inventory.IntegrationEvents.DistributorOrderRejectedIntegrationEvent>>();
            registration.AddConsumer<IntegrationEventConsumer<OrderPro.Modules.Inventory.IntegrationEvents.DistributorOrderReconciledIntegrationEvent>>();
            registration.AddConsumer<IntegrationEventConsumer<OrderPro.Modules.Inventory.IntegrationEvents.DistributorOrderOutcomeUnknownIntegrationEvent>>();
        };
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

        services.AddDbContext<OrderingDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Ordering))
                        .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>()));

        services.AddDbContext<OrderSagaDbContext>(options =>
            options.UseSqlServer(
                databaseConnectionString,
                sqlServerOptions => sqlServerOptions
                    .MigrationsHistoryTable("__OrderSagaMigrationsHistory", Schemas.Ordering)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<OrderingDbContext>());
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IDiscountCommitRecoveryStore, DiscountCommitRecoveryStore>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IOrderingPromotionCartApi, OrderingPromotionCartApi>();
        services.AddScoped<IOrderingCartApi, OrderingCartApi>();
        services.AddScoped<IOrderingPurchaseHistoryApi, OrderingPurchaseHistoryApi>();
        services.AddScoped<IOrderingApi, OrderingApi>();
        services.AddScoped<OrderPro.Modules.Ordering.Application.Abstractions.Inventory.IOrderStockReservationCoordinator, OrderPro.Modules.Ordering.Infrastructure.Inventory.OrderStockReservationCoordinator>();
        services.AddSingleton<ICartCache, CartCache>();
        services.AddScoped<IRoutingOperationRepository, RoutingOperationRepository>();
        services.AddScoped<IPaymentMethodRepository, PaymentMethodRepository>();
        services.AddScoped<IDeliveryMethodRepository, DeliveryMethodRepository>();
        services.AddScoped<IVendorOrderRepository, VendorOrderRepository>();
        services.AddScoped<IDistributorVendorOrderStatusRepository, DistributorVendorOrderStatusRepository>();
        services.AddScoped<IDeliveryAssignmentRepository, DeliveryAssignmentRepository>();
        services.AddScoped<IDeliveryStatusHistoryRepository, DeliveryStatusHistoryRepository>();
        services.AddScoped<IDeliverySlotRepository, DeliverySlotRepository>();
        services.AddScoped<IDeliveryRouteRepository, DeliveryRouteRepository>();
        services.AddScoped<IRouteStopRepository, RouteStopRepository>();
        services.AddScoped<IShipmentRepository, ShipmentRepository>();
        services.AddScoped<IProductSubstitutionRepository, ProductSubstitutionRepository>();
        services.AddScoped<IOrderExceptionRepository, OrderExceptionRepository>();
        services.AddScoped<IReturnRequestRepository, ReturnRequestRepository>();
        services.AddScoped<IReturnItemRepository, ReturnItemRepository>();
        services.AddScoped<IReturnReceiptRepository, ReturnReceiptRepository>();
        services.AddScoped<IDriverLiabilityRepository, DriverLiabilityRepository>();
        services.AddScoped<IRouteSettlementLineRepository, RouteSettlementLineRepository>();

        AddHttpClients(services, configuration);
        AddProofStorage(services, configuration);

        services.Configure<OutboxOptions>(configuration.GetSection("Ordering:Outbox"));
        services.ConfigureOptions<ConfigureProcessOutboxJob>();
        services.ConfigureOptions<ConfigureReconcileDiscountReservationsJob>();

        services.Configure<InboxOptions>(configuration.GetSection("Ordering:Inbox"));
        services.ConfigureOptions<ConfigureProcessInboxJob>();
        services.AddSingleton(_ =>
        {
            var options = new OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket.NeighbourhoodBasketOptions();
            configuration
                .GetSection(OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket.NeighbourhoodBasketOptions.SectionName)
                .Bind(options);
            return options;
        });
    }

    private static void AddHttpClients(IServiceCollection services, IConfiguration configuration)
    {
        AddClient<IVendorBranchLookupClient, VendorBranchLookupClient>(
            services,
            configuration,
            "Ordering:Pricing:BaseUrl",
            "Ordering.Pricing.VendorBranches");
        AddClient<ICatalogRuleClient, CatalogRuleClient>(services, configuration, "Ordering:Catalog:BaseUrl");
        AddClient<ICatalogProductLookupClient, CatalogProductLookupClient>(
            services,
            configuration,
            "Ordering:Catalog:BaseUrl",
            "Ordering.Catalog.Products");

        AddClient<ICustomerRuleClient, CustomerRuleClient>(services, configuration, "Ordering:Customers:BaseUrl");
        AddClient<IEngagementDiscountClient, EngagementDiscountClient>(
            services,
            configuration,
            "Ordering:Engagement:BaseUrl");
    }

    private static void AddClient<TClient, TImplementation>(
        IServiceCollection services,
        IConfiguration configuration,
        string key,
        string? name = null)
        where TClient : class
        where TImplementation : class, TClient
    {
        Uri baseAddress = configuration.GetValue<Uri>(key)
            ?? throw new InvalidOperationException($"{key} is required.");
        if (!baseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException($"{key} must be an absolute URI.");
        }

        IHttpClientBuilder builder = name is null
            ? services.AddHttpClient<TClient, TImplementation>()
            : services.AddHttpClient<TClient, TImplementation>(name);

        builder.ConfigureHttpClient(client =>
        {
            client.BaseAddress = baseAddress;
            client.Timeout = TimeSpan.FromSeconds(5);
        }).AddHttpMessageHandler<VisitorStoreSessionForwardingHandler>();
    }

    private static void AddProofStorage(IServiceCollection services, IConfiguration configuration)
    {
        string? storageRoot = configuration["Ordering:Proofs:StorageRoot"]?.Trim();
        if (string.IsNullOrWhiteSpace(storageRoot))
        {
            return;
        }

        services.AddSingleton(new ProofStorageOptions(storageRoot));
        services.AddSingleton<IProofObjectStore, FileSystemProofObjectStore>();
    }

    private static void AddDomainEventHandlers(this IServiceCollection services)
    {
        Type[] domainEventHandlers = Application.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler)))
            .ToArray();

        foreach (Type domainEventHandler in domainEventHandlers)
        {
            services.TryAddScoped(domainEventHandler);

            Type domainEvent = domainEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler = typeof(IdempotentDomainEventHandler<>).MakeGenericType(domainEvent);

            services.Decorate(domainEventHandler, closedIdempotentHandler);
        }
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
