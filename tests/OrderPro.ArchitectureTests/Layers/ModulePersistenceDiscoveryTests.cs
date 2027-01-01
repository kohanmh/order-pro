using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModulePersistenceDiscoveryTests
{
    // Frozen pre-discovery inventory: existing writer key, optional policy and worker.
    private static readonly (string Module, bool WriteKey, bool Policy, bool Worker)[] Expected =
    [
        ("Assistant", true, false, false), ("Catalog", true, true, true),
        ("Customers", true, true, true), ("DataImport", false, false, false),
        ("Engagement", false, true, false), ("FieldSales", false, false, false),
        ("Finance", false, true, true), ("Identity", false, false, true),
        ("Inventory", true, true, true), ("MarketingIntel", true, false, false),
        ("Notification", false, false, true), ("Ordering", false, true, true),
        ("Pricing", true, true, true), ("SalesAi", true, false, false)
    ];

    [Fact]
    public void Host_discovers_the_existing_owned_types_and_only_opted_in_idempotency_policies()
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
        Type[] contexts = MigrationExtensions.DiscoverModuleDbContexts(services);
        Assert.Equal(Expected.Length, contexts.Length);

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();
        Type[] workerContexts = [.. provider.GetServices<IHostedService>()
            .Select(worker => worker.GetType())
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(UnifiedMessagingWorker<,>))
            .Select(type => type.GenericTypeArguments[0])];
        Assert.Equal(8, workerContexts.Length);

        foreach ((string module, bool writeKey, bool policy, bool worker) in Expected)
        {
            Type context = Assert.Single(contexts, type => type.Name == module + "DbContext");
            ModulePersistenceTypes types = ModulePersistenceDiscovery.FromInfrastructure(context.Assembly);
            Assert.Same(types, ModulePersistenceDiscovery.FromInfrastructure(context.Assembly));
            Assert.Equal(module, types.Module);
            Assert.Equal(context, types.Context);
            Assert.Equal(module + "UnitOfWork", types.UnitOfWork.Name);
            Assert.Equal(module == "Customers" ? "ICustomersUnitOfWork" : "IUnitOfWork", types.Contract.Name);
            Assert.Equal(module + "WriteModule", types.WriteScope.Name);
            Assert.Equal(types.Contract.Assembly, types.WriteScope.Assembly);
            Assert.Equal(policy ? module + "IdempotencyPolicy" : null, types.Policy?.Name);

            Assert.Equal(worker, workerContexts.Contains(context));
            Assert.Equal(writeKey, services.Any(descriptor => descriptor.ServiceType == typeof(IDbConnectionFactory)
                && descriptor.IsKeyedService && Equals(descriptor.ServiceKey, types.WriteScope)));
            if (writeKey)
            {
                object factory = first.ServiceProvider.GetRequiredKeyedService<IDbConnectionFactory>(types.WriteScope);
                Assert.Same(factory, first.ServiceProvider.GetRequiredKeyedService<IDbConnectionFactory>(types.WriteScope));
                Assert.NotSame(factory, second.ServiceProvider.GetRequiredKeyedService<IDbConnectionFactory>(types.WriteScope));
            }

            Type publisher = typeof(ITransactionalEventPublisher<>).MakeGenericType(types.WriteScope);
            CheckScoped(publisher);
            Assert.Equal(types.UnitOfWork, Assert.Single(services, descriptor => descriptor.ServiceType == types.Contract).ImplementationType);
            Type[] idempotencyServices =
            [
                typeof(IBusinessIdempotency<>).MakeGenericType(types.WriteScope),
                typeof(IBusinessIdempotencyStore<>).MakeGenericType(types.WriteScope),
                typeof(IIdempotencyPolicy<>).MakeGenericType(types.WriteScope)
            ];
            foreach (Type service in idempotencyServices)
            {
                if (policy)
                {
                    CheckScoped(service);
                }
                else
                {
                    Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == service);
                }
            }

            if (policy)
            {
                Assert.Equal(types.Policy, Assert.Single(services, descriptor => descriptor.ServiceType == idempotencyServices[2]).ImplementationType);
                Assert.Equal(context, Assert.Single(services, descriptor => descriptor.ServiceType == idempotencyServices[1])
                    .ImplementationType!.GenericTypeArguments[1]);
            }
        }

        void CheckScoped(Type service)
        {
            ServiceDescriptor descriptor = Assert.Single(services, item => item.ServiceType == service);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            Assert.False(descriptor.IsKeyedService);
            object instance = first.ServiceProvider.GetRequiredService(service);
            Assert.Same(instance, first.ServiceProvider.GetRequiredService(service));
            Assert.NotSame(instance, second.ServiceProvider.GetRequiredService(service));
        }
    }

    [Fact]
    public void Discovery_rejects_non_module_assemblies_and_mismatched_route_owners()
    {
        Assert.Throws<InvalidOperationException>(() =>
            ModulePersistenceDiscovery.FromInfrastructure(typeof(ModulePersistenceDiscoveryTests).Assembly));
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() =>
            services.AddDiscoveredModuleMessaging(typeof(OrderPro.Modules.Customers.Infrastructure.Database.CustomersDbContext).Assembly,
                new ModuleMessagingRoutes("catalog"), new ModuleMessagingOptions()));
        Assert.Empty(services);
    }
}
