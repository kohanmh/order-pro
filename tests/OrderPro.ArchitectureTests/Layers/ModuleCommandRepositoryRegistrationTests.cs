using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleCommandRepositoryRegistrationTests
{
    // Acceptance inventory captured from the pre-discovery composition. Includes two
    // specialized transactional ports in FieldSales and Pricing, and the Identity alias.
    private static readonly (string Name, int Implementations, int Contracts)[] Expected =
    [
        ("Assistant", 5, 5), ("Catalog", 8, 8), ("Customers", 9, 9), ("DataImport", 3, 3),
        ("Engagement", 7, 7), ("FieldSales", 12, 12), ("Finance", 11, 11),
        ("Identity", 10, 11), ("Inventory", 12, 12), ("MarketingIntel", 20, 20),
        ("Notification", 1, 1), ("Ordering", 19, 19), ("Pricing", 6, 6), ("SalesAi", 7, 7)
    ];

    [Fact]
    public void Every_module_registers_its_existing_command_ports_once_and_preserves_scoped_instances()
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
        using IServiceScope firstScope = provider.CreateScope();
        using IServiceScope secondScope = provider.CreateScope();
        List<string> concreteRegistrations = [];
        foreach ((string module, int expectedImplementations, int expectedContracts) in Expected)
        {
            Type context = Assert.Single(contexts, type => type.Name == module + "DbContext");
            Type[] repositories = [.. context.Assembly.DefinedTypes.Where(type => type.IsClass && !type.IsAbstract
                && type.BaseType is { IsGenericType: true } parent
                && parent.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>))];
            Assert.Equal(expectedImplementations, repositories.Length);
            int contractCount = 0;
            foreach (Type implementation in repositories)
            {
                Type[] contracts = [.. implementation.GetInterfaces().Where(type =>
                    type.Assembly.GetName().Name is string name
                    && (name == $"OrderPro.Modules.{module}.Application" || name == $"OrderPro.Modules.{module}.Domain"))];
                Assert.NotEmpty(contracts);
                contractCount += contracts.Length;
                object? instance = null;
                foreach (Type contract in contracts)
                {
                    ServiceDescriptor descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == contract);
                    Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
                    object first = firstScope.ServiceProvider.GetRequiredService(contract);
                    Assert.IsType(implementation, first);
                    Assert.Same(first, firstScope.ServiceProvider.GetRequiredService(contract));
                    Assert.NotSame(first, secondScope.ServiceProvider.GetRequiredService(contract));
                    instance ??= first;
                    Assert.Same(instance, first);
                }

                if (services.Any(descriptor => descriptor.ServiceType == implementation))
                {
                    concreteRegistrations.Add(implementation.Name);
                    Assert.Same(instance, firstScope.ServiceProvider.GetRequiredService(implementation));
                }
                else
                {
                    Assert.Single(contracts);
                }
            }

            Assert.Equal(expectedContracts, contractCount);
        }

        Assert.Equal(["DiscountCommandRepository", "UserCommandRepository"],
            concreteRegistrations.Order(StringComparer.Ordinal));
    }
}