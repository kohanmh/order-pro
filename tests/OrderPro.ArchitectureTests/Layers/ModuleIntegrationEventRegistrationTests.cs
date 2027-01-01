using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleIntegrationEventRegistrationTests
{
    // Frozen mapping from the previous explicit registrations. Changes require a compatibility review.
    internal static readonly (string Module, string Contract, string Source, string HandlerKey, string Endpoint, int Version)[] Inbound =
    [
        ("Catalog", "VendorProductCreatedIntegrationEvent", "pricing", "catalog.vendor-product-created", "vendor-product-created-integration-event", 1),
        ("Catalog", "VendorProductUpdatedIntegrationEvent", "pricing", "catalog.vendor-product-updated", "vendor-product-updated-integration-event", 1),
        ("Catalog", "VendorProductArchivedIntegrationEvent", "pricing", "catalog.vendor-product-archived", "vendor-product-archived-integration-event", 1),
        ("Customers", "UserRegisteredIntegrationEvent", "identity", "customers.user-registered", "user-registered-integration-event", 1),
        ("Customers", "CustomerMobileConfirmedIntegrationEvent", "identity", "customers.mobile-confirmed", "customer-mobile-confirmed-integration-event", 1),
        ("Finance", "InvoiceIssuanceRequestedIntegrationEvent", "ordering", "finance.invoice-issuance-requested", "invoice-issuance-requested-integration-event", 1),
        ("Inventory", "InventoryReservationRequestedIntegrationEvent", "ordering", "inventory.reservation-requested", "inventory-reservation-requested-integration-event", 1),
        ("Inventory", "InventoryReleaseRequestedIntegrationEvent", "ordering", "inventory.release-requested", "inventory-release-requested-integration-event", 1),
        ("Notification", "OrderPlacedNotificationRequestedIntegrationEvent", "ordering", "notification.order-placed", "order-placed-notification-requested-integration-event", 1),
        ("Ordering", "OrderCancellationRequestedIntegrationEvent", "ordering", "ordering.cancellation-requested", "order-cancellation-requested-integration-event", 1),
        ("Ordering", "DistributorOrderAcceptedIntegrationEvent", "inventory", "ordering.distributor-accepted", "distributor-order-accepted-integration-event", 1),
        ("Ordering", "DistributorOrderRejectedIntegrationEvent", "inventory", "ordering.distributor-rejected", "distributor-order-rejected-integration-event", 1),
        ("Ordering", "DistributorOrderReconciledIntegrationEvent", "inventory", "ordering.distributor-reconciled", "distributor-order-reconciled-integration-event", 1),
        ("Ordering", "DistributorOrderOutcomeUnknownIntegrationEvent", "inventory", "ordering.distributor-outcomeunknown", "distributor-order-outcomeunknown-integration-event", 1),
        ("Ordering", "OrderCompletionRequestedIntegrationEvent", "ordering", "ordering.completion-requested", "order-completion-requested-integration-event", 1),
    ];

    private static readonly (string Module, string Contract, int Version)[] Outbound =
    [
        ("Finance", "InvoiceIssuedIntegrationEvent", 1),
        ("Finance", "InvoiceIssuanceFailedIntegrationEvent", 1),
        ("Identity", "UserRegisteredIntegrationEvent", 1),
        ("Identity", "CustomerMobileConfirmedIntegrationEvent", 1),
        ("Inventory", "InventoryReservedIntegrationEvent", 1),
        ("Inventory", "DistributorOrderAcceptedIntegrationEvent", 1),
        ("Inventory", "DistributorOrderRejectedIntegrationEvent", 1),
        ("Inventory", "DistributorOrderReconciledIntegrationEvent", 1),
        ("Inventory", "DistributorOrderOutcomeUnknownIntegrationEvent", 1),
        ("Inventory", "InventoryReleasedIntegrationEvent", 1),
        ("Inventory", "InventoryReservationFailedIntegrationEvent", 1),
        ("Ordering", "OrderSubmittedIntegrationEvent", 1),
        ("Ordering", "OrderCompletedIntegrationEvent", 1),
        ("Ordering", "OrderCanceledIntegrationEvent", 1),
        ("Pricing", "VendorProductCreatedIntegrationEvent", 1),
        ("Pricing", "VendorProductUpdatedIntegrationEvent", 1),
        ("Pricing", "VendorProductArchivedIntegrationEvent", 1),
    ];

    [Fact]
    public void Discovery_preserves_inbox_identity_endpoint_and_scoped_handler_registration()
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused";
        configuration["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true";
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddApplication([.. modules.Select(module => module.ApplicationAssembly)]);
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();
        int count = 0;
        foreach (IModuleBootstrapper bootstrapper in modules)
        {
            string module = bootstrapper.ApplicationAssembly.GetName().Name!.Split('.')[2];
            ModuleMessagingAssemblies scope = DiscoverScope(bootstrapper, services);
            var routes = new ModuleMessagingRoutes(module);
            var discoveredServices = new ServiceCollection();
            ModuleIntegrationEventRegistration.InboundRegistration[] registrations =
                ModuleIntegrationEventRegistration.DiscoverInbound(scope.HandlerAssemblies);
            ModuleIntegrationEventRegistration.AddHandlers(discoveredServices, routes, registrations);
            Assert.Equal(Inbound.Where(row => row.Module == module)
                    .OrderBy(row => row.HandlerKey, StringComparer.Ordinal),
                registrations.Select(item => (module, item.Route.Contract.Name, item.Route.Source,
                    item.Route.HandlerKey, item.Route.Endpoint, item.Route.Version))
                    .OrderBy(row => row.HandlerKey, StringComparer.Ordinal));
            Assert.Equal(registrations.Length, routes.Inbound.Count);
            foreach (ModuleIntegrationEventRegistration.InboundRegistration item in registrations)
            {
                ModuleMessagingRoutes.InboxRoute route = Assert.Single(routes.Inbound, route =>
                    route.HandlerKey == item.Route.HandlerKey && route.Version == item.Route.Version);
                Assert.Equal(item.Route.Contract, route.Contract);
                Assert.Equal(item.Route.Source, route.Source);
                Assert.Equal(item.Handler, route.Handler);
                Assert.Contains(route.Handler.Assembly, scope.HandlerAssemblies);
                ServiceDescriptor descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == route.Handler);
                Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
                object instance = first.ServiceProvider.GetRequiredService(route.Handler);
                Assert.Same(instance, first.ServiceProvider.GetRequiredService(route.Handler));
                Assert.NotSame(instance, second.ServiceProvider.GetRequiredService(route.Handler));
                count++;
            }
        }

        Assert.Equal(15, count);
        Assert.Equal(count, services.Count(descriptor => descriptor.ServiceType.IsClass
            && descriptor.ServiceType.IsAssignableTo(typeof(IIntegrationEventHandler))));
    }

    [Fact]
    public void Only_existing_transactional_outbound_contracts_are_discovered_at_their_original_versions()
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused";
        configuration["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true";
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));
        int count = 0;
        foreach (IModuleBootstrapper bootstrapper in modules)
        {
            string module = bootstrapper.ApplicationAssembly.GetName().Name!.Split('.')[2];
            ModuleMessagingAssemblies scope = DiscoverScope(bootstrapper, services);
            var routes = new ModuleMessagingRoutes(module);
            if (scope.IntegrationContracts is Assembly contracts)
            {
                ModuleIntegrationEventRegistration.AddOutgoing(routes, contracts);
            }
            Assert.Equal(Outbound.Where(row => row.Module == module).OrderBy(row => row.Contract, StringComparer.Ordinal),
                routes.Outbound.Select(pair => (Module: module, Contract: pair.Value.Name, pair.Key.Version))
                    .OrderBy(row => row.Contract, StringComparer.Ordinal));
            foreach (Type contract in routes.Outbound.Values)
            {
                Assert.Same(scope.IntegrationContracts, contract.Assembly);
            }

            count += routes.Outbound.Count;
        }

        Assert.Equal(17, count);
    }

    private static ModuleMessagingAssemblies DiscoverScope(IModuleBootstrapper module, IServiceCollection services)
    {
        string moduleName = module.ApplicationAssembly.GetName().Name!.Split('.')[2];
        Type context = Assert.Single(MigrationExtensions.DiscoverModuleDbContexts(services),
            type => type.Name == moduleName + "DbContext");
        Type unit = Assert.Single(services, descriptor => descriptor.ServiceType.IsInterface
            && descriptor.ServiceType.IsAssignableTo(typeof(ICommandUnitOfWork))
            && descriptor.ServiceType.Assembly == module.ApplicationAssembly).ServiceType;
        ModuleMessagingAssemblies scope = ModuleAssemblyDiscovery.ForMessaging(context, unit);
        Assert.Same(module.ApplicationAssembly, scope.Application);
        if (scope.Presentation is not null)
        {
            Assert.Equal($"OrderPro.Modules.{moduleName}.Presentation", scope.Presentation.GetName().Name);
        }

        if (scope.IntegrationContracts is not null)
        {
            Assert.Equal($"OrderPro.Modules.{moduleName}.IntegrationEvents", scope.IntegrationContracts.GetName().Name);
        }

        return scope;
    }

    [Fact]
    public void Unannotated_handler_fails_discovery_instead_of_inventing_a_route()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ModuleIntegrationEventRegistration.DiscoverInbound(typeof(UnannotatedHandler).Assembly));
    }

    private sealed record UnannotatedEvent(Guid Id, DateTime OccurredOnUtc) : IIntegrationEvent;
    private sealed class UnannotatedHandler : IntegrationEventHandler<UnannotatedEvent>
    {
        public override Task Handle(UnannotatedEvent integrationEvent, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}