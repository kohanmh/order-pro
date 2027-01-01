using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.BuildingBlocks.Infrastructure.Composition;

/// <summary>One opt-in composition entry point for a referenced module.</summary>
public interface IModuleBootstrapper
{
    string Name { get; }
    int Order { get; }
    Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf(GetType());

    int ConfigurationOrder => Order;
    bool UseExternalConnectionOverrides => false;
    int? ConsumerOrder => null;

    void RegisterServices(IServiceCollection services, IConfiguration configuration);

    Action<IRegistrationConfigurator, string>? ConfigureConsumers(IConfiguration configuration, string redisConnectionString) => null;
}