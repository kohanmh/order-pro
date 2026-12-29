using System.Reflection;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Catalog.Infrastructure;

namespace OrderPro.Modules.Catalog.Bootstrapper;

public static class CatalogModule
{
    public static Assembly ApplicationAssembly => Application.AssemblyReference.Assembly;

    public static IServiceCollection AddCatalogModule(this IServiceCollection services, IConfiguration configuration)
    {
        Assembly presentation = Presentation.AssemblyReference.Assembly;
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();
        services.AddCatalogInfrastructure(configuration, presentation);
        return services;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, string instanceId) =>
        CatalogInfrastructure.ConfigureConsumers(registration, instanceId);
}
