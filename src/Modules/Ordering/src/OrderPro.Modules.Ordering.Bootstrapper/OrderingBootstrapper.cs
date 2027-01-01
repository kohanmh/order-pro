using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Ordering.Bootstrapper;

public sealed class OrderingBootstrapper : IModuleBootstrapper
{
    public string Name => "ordering";
    public int Order => 40;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddOrderingModule(configuration);

    public int? ConsumerOrder => 10;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        OrderingModule.ConfigureConsumers(redisConnectionString, configuration);
}