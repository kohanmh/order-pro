using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Identity.Bootstrapper;

public sealed class IdentityBootstrapper : IModuleBootstrapper
{
    public string Name => "identity";
    public int Order => 10;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddIdentityModule(configuration);

    public int? ConsumerOrder => 80;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        IdentityModule.ConfigureConsumers(configuration);
}