using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Pricing.Bootstrapper;

public sealed class PricingBootstrapper : IModuleBootstrapper
{
    public string Name => "pricing";
    public int Order => 50;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddPricingModule(configuration);

    public int? ConsumerOrder => 40;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        PricingModule.ConfigureConsumers(configuration);
}