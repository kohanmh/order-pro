using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.SalesAi.Application.PublicApi;
using OrderPro.Modules.SalesAi.PublicApi.FieldSales;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.SalesAi.Infrastructure;

namespace OrderPro.Modules.SalesAi.Bootstrapper;

public static class SalesAiModule
{
    public static IServiceCollection AddSalesAiModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSalesAiInfrastructure(configuration);
        services.AddModulePublicApis(ModuleAssemblyDiscovery.ApplicationOf<SalesAiBootstrapper>());
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<SalesAiBootstrapper>());
        services.AddApiVersioningConfiguration();
        return services;
    }
}