using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleDomainEventRegistrationTests
{
    // Pre-discovery production routing inventory. Domain type names are persisted in Outbox.Type.
    private static readonly (string Module, string Event, string Handler)[] Expected =
    [
        ("Finance", "InvoiceIssuedDomainEvent", "InvoiceIssuedDomainEventHandler"),
        ("Identity", "UserRegisteredDomainEvent", "UserRegisteredDomainEventHandler"),
        ("Identity", "CustomerMobileConfirmedDomainEvent", "CustomerMobileConfirmedDomainEventHandler"),
        ("Inventory", "InventoryReservedDomainEvent", "InventoryReservedDomainEventHandler"),
        ("Inventory", "InventoryReleasedDomainEvent", "InventoryReleasedDomainEventHandler"),
        ("Inventory", "InventoryReservationFailedDomainEvent", "InventoryReservationFailedDomainEventHandler"),
        ("Ordering", "OrderSubmittedDomainEvent", "OrderSubmittedDomainEventHandler"),
        ("Ordering", "OrderCompletedDomainEvent", "OrderCompletedDomainEventHandler"),
        ("Ordering", "OrderCanceledDomainEvent", "OrderCanceledDomainEventHandler"),
        ("Pricing", "VendorProductCreatedDomainEvent", "VendorProductCreatedDomainEventHandler"),
        ("Pricing", "VendorProductUpdatedDomainEvent", "VendorProductUpdatedDomainEventHandler"),
        ("Pricing", "VendorProductArchivedDomainEvent", "VendorProductArchivedDomainEventHandler")
    ];

    [Fact]
    public void Discovery_preserves_current_domain_routes_and_scoped_host_registrations()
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

        Type[] contexts = MigrationExtensions.DiscoverModuleDbContexts(services);
        Assert.Equal(14, modules.Length);
        int count = 0;
        foreach (IModuleBootstrapper module in modules)
        {
            string moduleName = module.ApplicationAssembly.GetName().Name!.Split('.')[2];
            var routes = new ModuleMessagingRoutes(module.Name);
            var discoveredServices = new ServiceCollection();
            Type context = Assert.Single(contexts, type => type.Name == moduleName + "DbContext");
            Type contractOwner = Assert.Single(services, descriptor =>
                    descriptor.ServiceType.IsInterface
                    && descriptor.ServiceType.IsAssignableTo(typeof(ICommandUnitOfWork))
                    && descriptor.ServiceType.Assembly == module.ApplicationAssembly)
                .ServiceType;
            ModuleDomainEventRegistration.AddHandlers(discoveredServices, routes, context, contractOwner);
            (string Event, string Handler)[] actual = [.. routes.Domain.SelectMany(pair =>
                pair.Value.Select(handler => (Event: pair.Key.Name, Handler: handler.Name)))];
            Assert.Equal(Expected.Where(row => row.Module == moduleName)
                    .Select(row => (row.Event, row.Handler)).OrderBy(row => row.Event, StringComparer.Ordinal),
                actual.OrderBy(row => row.Event, StringComparer.Ordinal));
            Assert.Equal(actual.Length, discoveredServices.Count);

            foreach ((Type contract, List<Type> handlers) in routes.Domain)
            {
                Assert.Equal($"OrderPro.Modules.{moduleName}.Domain", contract.Assembly.GetName().Name);
                foreach (Type handler in handlers)
                {
                    Assert.Same(module.ApplicationAssembly, handler.Assembly);
                    ServiceDescriptor descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == handler);
                    Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
                    object instance = first.ServiceProvider.GetRequiredService(handler);
                    Assert.IsType(handler, instance);
                    Assert.Same(instance, first.ServiceProvider.GetRequiredService(handler));
                    Assert.NotSame(instance, second.ServiceProvider.GetRequiredService(handler));
                    count++;
                }
            }
        }

        Assert.Equal(Expected.Length, count);
        Assert.Equal(Expected.Length, services.Count(descriptor => descriptor.ServiceType.IsClass
            && descriptor.ServiceType.IsAssignableTo(typeof(IDomainEventHandler))));
    }

    [Fact]
    public void Discovery_uses_exact_events_and_deterministic_order_excluding_abstract_and_open_types()
    {
        var routes = new ModuleMessagingRoutes("probe");
        var services = new ServiceCollection();
        ModuleDomainEventRegistration.AddHandlers(services, routes, typeof(ProbeContext), typeof(IProbeUnitOfWork));

        Assert.Equal([typeof(AlphaHandler), typeof(ZetaHandler)], routes.Domain[typeof(ProbeEvent)]);
        Assert.Equal([typeof(DerivedHandler)], routes.Domain[typeof(DerivedEvent)]);
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(AbstractHandler)
            || descriptor.ServiceType == typeof(OpenHandler<>));
        Assert.Throws<InvalidOperationException>(() =>
            ModuleDomainEventRegistration.AddHandlers(services, routes, typeof(ProbeContext), typeof(IProbeUnitOfWork)));
    }

    [Fact]
    public void Discovery_rejects_shared_or_foreign_unit_of_work_contracts()
    {
        var routes = new ModuleMessagingRoutes("probe");
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() =>
            ModuleDomainEventRegistration.AddHandlers(services, routes, typeof(ProbeContext), typeof(ICommandUnitOfWork)));
        Assert.Throws<InvalidOperationException>(() =>
            ModuleDomainEventRegistration.AddHandlers(services, routes, typeof(ProbeContext),
                typeof(OrderPro.Modules.Customers.Application.Abstractions.Data.ICustomersUnitOfWork)));
        Assert.Empty(services);
        Assert.Empty(routes.Domain);
    }

    private interface IProbeUnitOfWork : ICommandUnitOfWork;
    private sealed class ProbeContext : DbContext;
    private record ProbeEvent(Guid Id, DateTime OccurredOnUtc) : IDomainEvent;
    private sealed record DerivedEvent(Guid Id, DateTime OccurredOnUtc) : ProbeEvent(Id, OccurredOnUtc);
    private abstract class AbstractHandler : DomainEventHandler<ProbeEvent>;
    private sealed class OpenHandler<T> : DomainEventHandler<T> where T : IDomainEvent
    {
        public override Task Handle(T domainEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class AlphaHandler : AbstractHandler
    {
        public override Task Handle(ProbeEvent domainEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class ZetaHandler : AbstractHandler
    {
        public override Task Handle(ProbeEvent domainEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class DerivedHandler : DomainEventHandler<DerivedEvent>
    {
        public override Task Handle(DerivedEvent domainEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
