using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Inventory.Infrastructure.Distributor;
using OrderPro.Modules.Inventory.Infrastructure.PublicApi;
using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Identity;
using OrderPro.Modules.Inventory.Infrastructure.Identity;
using OrderPro.Modules.Inventory.Application.Reservations.Events;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Stock.Events;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using OrderPro.Modules.Inventory.Infrastructure.Database.Commands;
using OrderPro.Modules.Inventory.Infrastructure.Inventory;
using OrderPro.Modules.Inventory.Infrastructure.Warehouses;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Infrastructure;

public static class InventoryInfrastructure
{
    public static void AddInventoryInfrastructure(this IServiceCollection services, IConfiguration configuration, Assembly handlers)
    {
        (string read, string write) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(InventoryQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(InventoryWriteModule), (_, _) => new DbConnectionFactory(write));
        services.AddModuleReadPersistence<InventoryQueryModule>(configuration, "inventory", Schemas.Inventory,
            typeof(InventoryInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.AddDbContext<InventoryDbContext>((sp, options) =>
        {
            options.UseSqlServer(write, sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Inventory));
            options.AddModuleDomainOutbox<InventoryDbContext>(sp);
        });
        services.AddModuleCommandPersistence<InventoryDbContext, IUnitOfWork, InventoryUnitOfWork>();
        services.AddScoped<IWarehouseCommandRepository, WarehouseRepository>();
        services.AddScoped<IStockCommandRepository, StockRepository>();
        services.AddScoped<IStockMovementCommandRepository, StockMovementRepository>();
        services.AddScoped<IStockReservationCommandRepository, StockReservationRepository>();
        services.AddScoped<IStockReservationLotAllocationCommandRepository, StockReservationLotAllocationRepository>();
        services.AddScoped<IInventoryLotCommandRepository, InventoryLotRepository>();
        services.AddScoped<IPurchaseReceiptCommandRepository, PurchaseReceiptRepository>();
        services.AddScoped<IStockTransferCommandRepository, StockTransferRepository>();
        services.AddScoped<ICycleCountCommandRepository, CycleCountRepository>();
        services.AddModuleBusinessIdempotency<InventoryWriteModule, InventoryDbContext, OrderPro.Modules.Inventory.Application.Abstractions.Idempotency.InventoryIdempotencyPolicy>();
        services.AddScoped<IRouteReturnReceiptCommandRepository, RouteReturnReceiptRepository>();
        services.AddScoped<StockTransferWorkflow>();
        services.AddScoped<IInventoryCaller, InventoryCaller>();
        services.AddScoped<IDistributorStockReservationApi, DistributorStockReservationApi>();
        services.AddScoped<IDistributorReservationLookup, DistributorReservationLookup>();
        services.AddScoped<IDistributorTransferEventCommandRepository, DistributorTransferEventCommandRepository>();
        services.AddScoped<IDistributorReservationCommandRepository, DistributorReservationCommandRepository>();
        services.ConfigureOptions<ConfigureProcessDistributorTransferEventsJob>();
        services.AddHttpContextAccessor();
        services.AddScoped<InventoryReservedDomainEventHandler>();
        services.AddScoped<InventoryReleasedDomainEventHandler>();
        services.AddScoped<InventoryReservationFailedDomainEventHandler>();
        foreach (Type handler in handlers.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IIntegrationEventHandler))))
        {
            services.TryAddScoped(handler);
        }
        var routes = new ModuleMessagingRoutes("inventory", preserveLegacyTypedInbox: true);
        routes.AddInboxHandler<InventoryReservationRequestedIntegrationEvent>(handlers, "ordering", "inventory.reservation-requested");
        routes.AddInboxHandler<InventoryReleaseRequestedIntegrationEvent>(handlers, "ordering", "inventory.release-requested");
        routes.AddDomainHandler<InventoryReservedDomainEvent, InventoryReservedDomainEventHandler>();
        routes.AddDomainHandler<InventoryReleasedDomainEvent, InventoryReleasedDomainEventHandler>();
        routes.AddDomainHandler<InventoryReservationFailedDomainEvent, InventoryReservationFailedDomainEventHandler>();
        routes.AddOutgoing<InventoryReservedIntegrationEvent>();
        routes.AddOutgoing<DistributorOrderAcceptedIntegrationEvent>();         routes.AddOutgoing<DistributorOrderRejectedIntegrationEvent>();         routes.AddOutgoing<DistributorOrderReconciledIntegrationEvent>();         routes.AddOutgoing<DistributorOrderOutcomeUnknownIntegrationEvent>();
        routes.AddOutgoing<InventoryReleasedIntegrationEvent>();
        routes.AddOutgoing<InventoryReservationFailedIntegrationEvent>();
        services.AddModuleMessaging<InventoryWriteModule, InventoryDbContext, IUnitOfWork>(routes,
            GetInventoryMessagingOptions(configuration), handlers);
    }

    public static ModuleMessagingOptions GetInventoryMessagingOptions(IConfiguration configuration)
    {
        IConfigurationSection messaging = configuration.GetSection("Inventory:Messaging");
        if (messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts"))
        {
            throw new InvalidOperationException("Inventory requires Unified messaging.");
        }
        IConfigurationSection unified = messaging.GetSection("Unified");
        foreach (string name in new[] { "Inbox", "Outbox" })
        {
            IConfigurationSection legacy = configuration.GetSection($"Inventory:{name}");
            if ((legacy["BatchSize"] is not null && unified["Delivery:BatchSize"] is null)
                || (legacy["IntervalInSeconds"] is not null && unified["Delivery:PollMilliseconds"] is null))
            {
                throw new InvalidOperationException("Migrate Inventory legacy Inbox/Outbox to Inventory:Messaging:Unified:Delivery.");
            }
        }
        var options = new ModuleMessagingOptions { Delivery = new() { BatchSize = 50, PollMilliseconds = 5_000 } };
        unified.Bind(options);
        return options;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, string instanceId, ModuleMessagingOptions options)
    {
        registration.AddModuleEnvelopeConsumer<InventoryDbContext, IUnitOfWork>("inventory", options);
        registration.AddModuleContractConsumer<InventoryDbContext, IUnitOfWork, InventoryReservationRequestedIntegrationEvent>("inventory-reservation-requested-integration-event", instanceId);
        registration.AddModuleContractConsumer<InventoryDbContext, IUnitOfWork, InventoryReleaseRequestedIntegrationEvent>("inventory-release-requested-integration-event", instanceId);
    }
}
