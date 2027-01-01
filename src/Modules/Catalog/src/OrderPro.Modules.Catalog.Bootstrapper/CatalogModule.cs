using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.Catalog.Application;
using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.Bootstrapper;

public static class CatalogModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<CatalogBootstrapper>();

    public static IServiceCollection AddCatalogModule(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly presentation = ModuleAssemblyDiscovery.PresentationOf<CatalogBootstrapper>();
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();
        services.AddCatalogApplication();
        services.AddCatalogInfrastructure(configuration);
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(IConfiguration configuration)
    {
        ModuleMessagingOptions options = CatalogInfrastructure.GetCatalogMessagingOptions(configuration);
        return (registration, instanceId) => CatalogInfrastructure.ConfigureConsumers(registration, instanceId, options);
    }
}
