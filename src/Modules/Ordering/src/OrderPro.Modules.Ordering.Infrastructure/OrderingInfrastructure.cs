using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Infrastructure.Inventory;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Application.Orders.Events;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.PublicApi.OrderItems;
using OrderPro.Modules.Ordering.Application.Carts;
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
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Infrastructure.Carts;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Delivery;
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
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Infrastructure.Identity;

namespace OrderPro.Modules.Ordering.Infrastructure;

public static class OrderingInfrastructure
{
    public static void AddOrderingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {


        DapperDateOnlyMapping.Register();
        (string read, string databaseConnectionString) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory>(typeof(OrderingQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddModuleReadPersistence<OrderingQueryModule>(configuration, "ordering", Schemas.Ordering,
            typeof(OrderingInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);

        services.AddDbContext<OrderingDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Ordering))
                        .AddModuleDomainOutbox<OrderingDbContext>(sp));

        services.AddDbContext<OrderSagaDbContext>(options =>
            options.UseSqlServer(
                databaseConnectionString,
                sqlServerOptions => sqlServerOptions
                    .MigrationsHistoryTable("__OrderSagaMigrationsHistory", Schemas.Ordering)));

        services.AddModuleCommandPersistence<OrderingDbContext, IUnitOfWork, OrderingUnitOfWork>();
        services.AddModuleBusinessIdempotency<OrderingWriteModule, OrderingDbContext, OrderPro.Modules.Ordering.Application.Abstractions.Idempotency.OrderingIdempotencyPolicy>();
        services.AddScoped<IOrderCommandRepository, OrderCommandRepository>();
        services.AddScoped<IOrderStockReservationCoordinator, OrderStockReservationCoordinator>();
        services.AddScoped<IDistributorVendorOrderStatusRepository, DistributorVendorOrderStatusRepository>();
        services.AddScoped<IDiscountCommitRecoveryStore, DiscountCommitRecoveryStore>();
        services.AddScoped<ICartCommandRepository, CartCommandRepository>();
        services.AddHttpContextAccessor();
        services.AddScoped<IOrderingCaller, OrderingCaller>();
        services.AddScoped<IOrderingCartCaller, OrderingCartCaller>();
        services.AddScoped<IPaymentMethodCommandRepository, PaymentMethodCommandRepository>();
        services.AddScoped<IDeliveryMethodCommandRepository, DeliveryMethodCommandRepository>();
        services.AddScoped<IVendorOrderCommandRepository, VendorOrderCommandRepository>();
        services.AddScoped<IDeliveryAssignmentCommandRepository, DeliveryAssignmentCommandRepository>();
        services.AddScoped<IDeliveryStatusHistoryCommandRepository, DeliveryStatusHistoryCommandRepository>();
        services.AddScoped<IDeliverySlotCommandRepository, DeliverySlotCommandRepository>();
        services.AddScoped<IDeliveryRouteCommandRepository, DeliveryRouteCommandRepository>();
        services.AddScoped<IRouteStopCommandRepository, RouteStopCommandRepository>();
        services.AddScoped<IShipmentCommandRepository, ShipmentCommandRepository>();
        services.AddScoped<IProductSubstitutionCommandRepository, ProductSubstitutionCommandRepository>();
        services.AddScoped<IOrderExceptionCommandRepository, OrderExceptionCommandRepository>();
        services.AddScoped<IReturnRequestCommandRepository, ReturnRequestCommandRepository>();
        services.AddScoped<IReturnItemCommandRepository, ReturnItemCommandRepository>();
        services.AddScoped<IReturnReceiptCommandRepository, ReturnReceiptCommandRepository>();
        services.AddScoped<IDriverLiabilityCommandRepository, DriverLiabilityCommandRepository>();
        services.AddScoped<IRouteSettlementLineCommandRepository, RouteSettlementLineCommandRepository>();

        services.AddScoped<IEngagementDiscountClient, InProcessEngagementDiscountClient>();
        AddProofStorage(services, configuration);



        System.Reflection.Assembly handlers = Application.AssemblyReference.Assembly;
        services.AddScoped<OrderSubmittedDomainEventHandler>();
        services.AddScoped<OrderCompletedDomainEventHandler>();
        services.AddScoped<OrderCanceledDomainEventHandler>();
        foreach (Type handler in handlers.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IIntegrationEventHandler))))
        {
            services.TryAddScoped(handler);
        }
        var routes = new ModuleMessagingRoutes("ordering", preserveLegacyTypedInbox: true);
        routes.AddInboxHandler<OrderCancellationRequestedIntegrationEvent>(handlers, "ordering", "ordering.cancellation-requested");
        routes.AddInboxHandler<DistributorOrderAcceptedIntegrationEvent>(handlers, "inventory", "ordering.distributor-accepted");
        routes.AddInboxHandler<DistributorOrderRejectedIntegrationEvent>(handlers, "inventory", "ordering.distributor-rejected");
        routes.AddInboxHandler<DistributorOrderReconciledIntegrationEvent>(handlers, "inventory", "ordering.distributor-reconciled");
        routes.AddInboxHandler<DistributorOrderOutcomeUnknownIntegrationEvent>(handlers, "inventory", "ordering.distributor-outcomeunknown");
        routes.AddInboxHandler<OrderCompletionRequestedIntegrationEvent>(handlers, "ordering", "ordering.completion-requested");
        routes.AddDomainHandler<OrderSubmittedDomainEvent, OrderSubmittedDomainEventHandler>();
        routes.AddDomainHandler<OrderCompletedDomainEvent, OrderCompletedDomainEventHandler>();
        routes.AddDomainHandler<OrderCanceledDomainEvent, OrderCanceledDomainEventHandler>();
        routes.AddOutgoing<OrderSubmittedIntegrationEvent>();
        routes.AddOutgoing<OrderCompletedIntegrationEvent>();
        routes.AddOutgoing<OrderCanceledIntegrationEvent>();
        routes.SetDomainFailurePolicy(OutboxRetryPolicy.Classify);
        services.AddModuleMessaging<OrderingWriteModule, OrderingDbContext, IUnitOfWork>(routes, GetOrderingMessagingOptions(configuration), handlers);
        services.ConfigureOptions<ConfigureReconcileDiscountReservationsJob>();



        services.AddSingleton(_ =>
        {
            var options = new OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket.NeighbourhoodBasketOptions();
            configuration
                .GetSection(OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket.NeighbourhoodBasketOptions.SectionName)
                .Bind(options);
            return options;
        });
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

    public static ModuleMessagingOptions GetOrderingMessagingOptions(IConfiguration configuration)
    {
        IConfigurationSection messaging = configuration.GetSection("Ordering:Messaging");
        if (messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts")
            || configuration.GetSection("Ordering:Inbox").Exists() || configuration.GetSection("Ordering:Outbox").Exists())
        {
            throw new InvalidOperationException("Ordering requires Unified messaging settings. Migrate legacy Inbox/Outbox options.");
        }
        IConfigurationSection unified = messaging.GetSection("Unified");
        var options = new ModuleMessagingOptions { Delivery = new() { BatchSize = 50, PollMilliseconds = 5_000, MaxAttempts = 10 } };
        unified.Bind(options);
        return options;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, string instanceId, ModuleMessagingOptions options)
    {
        registration.AddModuleEnvelopeConsumer<OrderingDbContext, IUnitOfWork>("ordering", options);
        registration.AddModuleContractConsumer<OrderingDbContext, IUnitOfWork, OrderCancellationRequestedIntegrationEvent>("order-cancellation-requested-integration-event", instanceId);
        registration.AddModuleContractConsumer<OrderingDbContext, IUnitOfWork, DistributorOrderAcceptedIntegrationEvent>("distributor-order-accepted-integration-event", instanceId);
        registration.AddModuleContractConsumer<OrderingDbContext, IUnitOfWork, DistributorOrderRejectedIntegrationEvent>("distributor-order-rejected-integration-event", instanceId);
        registration.AddModuleContractConsumer<OrderingDbContext, IUnitOfWork, DistributorOrderReconciledIntegrationEvent>("distributor-order-reconciled-integration-event", instanceId);
        registration.AddModuleContractConsumer<OrderingDbContext, IUnitOfWork, DistributorOrderOutcomeUnknownIntegrationEvent>("distributor-order-outcomeunknown-integration-event", instanceId);
        registration.AddModuleContractConsumer<OrderingDbContext, IUnitOfWork, OrderCompletionRequestedIntegrationEvent>("order-completion-requested-integration-event", instanceId);
    }
}