using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Customers.Bootstrapper;

public sealed class CustomersBootstrapper : IModuleBootstrapper
{
    public string Name => "customers";
    public int Order => 20;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;
    public int ConfigurationOrder => 0;
    public bool UseExternalConnectionOverrides => true;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddCustomersModule(configuration);

    public int? ConsumerOrder => 20;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        CustomersModule.ConfigureConsumers(configuration);
}