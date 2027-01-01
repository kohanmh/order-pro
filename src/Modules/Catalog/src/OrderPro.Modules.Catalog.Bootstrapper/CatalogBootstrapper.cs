using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.Modules.Catalog.Bootstrapper;

public sealed class CatalogBootstrapper : IModuleBootstrapper
{
    public string Name => "catalog";
    public int Order => 30;
    public Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public void RegisterServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddCatalogModule(configuration);

    public int? ConsumerOrder => 30;

    public Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration, string redisConnectionString) =>
        CatalogModule.ConfigureConsumers(configuration);
}