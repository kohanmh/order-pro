using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Inventory.Infrastructure.Distributor;
using OrderPro.Modules.Inventory.Infrastructure.PublicApi;
using System.Reflection;
using MassTransit;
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
    public static void AddInventoryInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        (string read, string write) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(InventoryQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddDiscoveredModuleWriteConnection(System.Reflection.Assembly.GetExecutingAssembly(), write);
        services.AddModuleReadPersistence<InventoryQueryModule>(configuration, "inventory", Schemas.Inventory,
            scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.AddDiscoveredModuleCommandPersistence(System.Reflection.Assembly.GetExecutingAssembly(),
            write, Schemas.Inventory);
        services.AddScoped<StockTransferWorkflow>();
        services.AddScoped<IInventoryCaller, InventoryCaller>();
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());
        services.AddScoped<IDistributorReservationLookup, DistributorReservationLookup>();
        services.AddDiscoveredModuleQuartzJobs(System.Reflection.Assembly.GetExecutingAssembly());
        services.AddHttpContextAccessor();
        var routes = new ModuleMessagingRoutes("inventory", preserveLegacyTypedInbox: true);
        services.AddDiscoveredModuleMessaging(System.Reflection.Assembly.GetExecutingAssembly(), routes,
            GetInventoryMessagingOptions(configuration));
    }

    public static ModuleMessagingOptions GetInventoryMessagingOptions(IConfiguration configuration)
    {
        return ModuleMessagingConfiguration.Read(configuration, "Inventory",
            ModuleMessagingConfiguration.StandardDeliveryDefaults(), "Inventory requires Unified messaging.",
            new LegacyMessagingSections(LegacyMessagingSectionPolicy.RequireUnifiedReplacement, ["Inbox", "Outbox"],
                "Migrate Inventory legacy Inbox/Outbox to Inventory:Messaging:Unified:Delivery."));
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, string instanceId, ModuleMessagingOptions options)
    {
        registration.AddDiscoveredModuleEnvelopeConsumer(System.Reflection.Assembly.GetExecutingAssembly(), "inventory", options);
        registration.AddDiscoveredModuleContractConsumers(System.Reflection.Assembly.GetExecutingAssembly(), instanceId);
    }
}
