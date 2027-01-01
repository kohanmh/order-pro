using MassTransit;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Api.Extensions;

internal static class ModuleRegistrationExtensions
{
    internal static IModuleBootstrapper[] DiscoverModules() =>
        ModuleBootstrapperDiscovery.FromHost(typeof(ModuleRegistrationExtensions).Assembly);

    internal static void AddOrderProModules(this IServiceCollection services, IReadOnlyList<IModuleBootstrapper> modules,
        Func<IModuleBootstrapper, IConfiguration> configuration)
    {
        foreach (IModuleBootstrapper module in modules)
        {
            module.RegisterServices(services, configuration(module));
        }
    }

    internal static Action<IRegistrationConfigurator, string>[] ConfigureModuleConsumers(
        this IReadOnlyList<IModuleBootstrapper> modules, Func<IModuleBootstrapper, IConfiguration> configuration,
        string redisConnectionString)
    {
        List<Action<IRegistrationConfigurator, string>> consumers = [];
        foreach (IModuleBootstrapper module in modules.OrderBy(module => module.ConsumerOrder ?? int.MaxValue)
                     .ThenBy(module => module.Name, StringComparer.Ordinal))
        {
            Action<IRegistrationConfigurator, string>? callback = module.ConfigureConsumers(configuration(module), redisConnectionString);
            if (module.ConsumerOrder.HasValue != (callback is not null))
            {
                throw new InvalidOperationException($"Module {module.Name} must declare both its consumer order and configuration, or neither.");
            }

            if (callback is not null)
            {
                consumers.Add(callback);
            }
        }

        return [.. consumers];
    }
}