using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModuleBootstrapperTests
{
    [Fact]
    public void Host_manifest_discovers_all_referenced_modules_in_the_existing_registration_order()
    {
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();

        // Explicit acceptance inventory; runtime module discovery does not depend on this list.
        Assert.Equal(["identity", "customers", "catalog", "ordering", "pricing", "inventory", "finance",
            "fieldsales", "engagement", "notification", "marketingintel", "assistant", "salesai", "dataImport"],
            modules.Select(module => module.Name));
        Assert.Equal(14, modules.Select(module => module.ApplicationAssembly).Distinct().Count());
        Assert.All(modules, module =>
            Assert.Equal($"OrderPro.Modules.{module.Name}.Application", module.ApplicationAssembly.GetName().Name,
                ignoreCase: true));
        Assert.Equal(["customers", "identity", "catalog", "ordering", "pricing", "inventory", "finance",
            "fieldsales", "engagement", "notification", "marketingintel", "assistant", "salesai", "dataImport"],
            modules.OrderBy(module => module.ConfigurationOrder).Select(module => module.Name));
        Assert.Equal(["ordering", "customers", "catalog", "pricing", "inventory", "finance", "notification", "identity"],
            modules.Where(module => module.ConsumerOrder.HasValue).OrderBy(module => module.ConsumerOrder).Select(module => module.Name));
        Assert.Equal("customers", Assert.Single(modules, module => module.UseExternalConnectionOverrides).Name);
    }

    [Fact]
    public void Discovery_is_independent_of_assembly_order_and_rejects_unregistered_assemblies()
    {
        IModuleBootstrapper[] expected = ModuleRegistrationExtensions.DiscoverModules();
        Assembly[] reversed = [.. expected.Reverse().Select(module => module.GetType().Assembly)];

        Assert.Equal(expected.Select(module => module.Name),
            ModuleBootstrapperDiscovery.FromAssemblies(reversed).Select(module => module.Name));
        Assert.Throws<InvalidOperationException>(() => ModuleBootstrapperDiscovery.FromAssemblies([]));
        Assert.Throws<InvalidOperationException>(() => ModuleBootstrapperDiscovery.FromAssemblies([typeof(IModuleBootstrapper).Assembly]));
        Assert.Throws<InvalidOperationException>(() => ModuleBootstrapperDiscovery.FromHost(typeof(IModuleBootstrapper).Assembly));
    }

    [Fact]
    public void Consumer_callbacks_are_discovered_in_order_and_receive_their_own_configuration()
    {
        var first = new ProbeBootstrapper("first", 20, 10);
        var second = new ProbeBootstrapper("second", 10, 20);
        var noConsumers = new ProbeBootstrapper("none", 30, null);
        IModuleBootstrapper[] modules = [second, noConsumers, first];
        List<string> configured = [];
        Action<IRegistrationConfigurator, string>[] callbacks = modules.ConfigureModuleConsumers(module =>
        {
            configured.Add(module.Name);
            return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ProbeName"] = module.Name
            }).Build();
        }, "fixture-redis");

        Assert.Equal(["first", "second", "none"], configured);
        Assert.Equal(2, callbacks.Length);
        Assert.Equal("first", first.ReceivedName);
        Assert.Equal("second", second.ReceivedName);
        Assert.Equal("fixture-redis", first.ReceivedRedis);
        Assert.Equal("fixture-redis", second.ReceivedRedis);
    }

    [Fact]
    public void Module_configuration_keeps_external_customer_connection_precedence_without_affecting_other_modules()
    {
        using var config = new ConfigurationManager();
        config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ReadDatabase"] = "global-reader",
            ["ConnectionStrings:WriteDatabase"] = "global-writer",
            ["ModuleConnectionOverrides:customers:ConnectionStrings:ReadDatabase"] = "customer-module-reader",
            ["ModuleConnectionOverrides:identity:ConnectionStrings:ReadDatabase"] = "identity-module-reader"
        });
        var environment = new HostingEnvironment { EnvironmentName = "Production" };
        const string customerRead = "external-reader";
        IConfiguration customer = config.ForModuleWithExternalConnectionOverrides("customers", environment,
            [$"--ModuleConnectionOverrides:customers:ConnectionStrings:ReadDatabase={customerRead}"]);
        IConfiguration identity = config.ForModule("identity");

        Assert.Equal(customerRead, customer.GetConnectionString("ReadDatabase"));
        Assert.Equal("global-writer", customer.GetConnectionString("WriteDatabase"));
        Assert.Equal("identity-module-reader", identity.GetConnectionString("ReadDatabase"));
        Assert.Equal("global-reader", config.GetConnectionString("ReadDatabase"));
    }

    private sealed class ProbeBootstrapper(string name, int order, int? consumerOrder) : IModuleBootstrapper
    {
        public string Name => name;
        public int Order => order;
        public int? ConsumerOrder => consumerOrder;
        public Assembly ApplicationAssembly => typeof(ProbeBootstrapper).Assembly;
        public string? ReceivedName { get; private set; }
        public string? ReceivedRedis { get; private set; }

        public void RegisterServices(IServiceCollection services, IConfiguration configuration) { }

        public Action<IRegistrationConfigurator, string>? ConfigureConsumers(IConfiguration configuration, string redisConnectionString)
        {
            ReceivedName = configuration["ProbeName"];
            ReceivedRedis = redisConnectionString;
            return ConsumerOrder.HasValue ? (_, _) => { } : null;
        }
    }
}