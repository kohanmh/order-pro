using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.FieldSales.Application.Visits.PublicApi;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.FieldSales.Application.Visitors.PublicApi;
using OrderPro.Modules.FieldSales.Infrastructure;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.Bootstrapper;

public static class FieldSalesModule
{
    public static Assembly ApplicationAssembly => ModuleAssemblyDiscovery.ApplicationOf<FieldSalesBootstrapper>();

    public static IServiceCollection AddFieldSalesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<FieldSalesBootstrapper>());
        services.AddApiVersioningConfiguration();
        services.AddFieldSalesInfrastructure(configuration);
        services.AddModulePublicApis(ModuleAssemblyDiscovery.ApplicationOf<FieldSalesBootstrapper>());
        return services;
    }
}
