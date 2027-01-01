using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Inventory.Bootstrapper;

public sealed class InventoryBootstrapper : IModuleBootstrapper
{
    public string Name => "inventory";
    public int Order => 60;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddInventoryModule(configuration);

    public int? ConsumerOrder => 50;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        InventoryModule.ConfigureConsumers(configuration);
}