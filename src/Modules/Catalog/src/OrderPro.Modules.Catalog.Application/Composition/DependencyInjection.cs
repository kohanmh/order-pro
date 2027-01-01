using OrderPro.BuildingBlocks.Application.Composition;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Application.PublicApi;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services)
    {
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());
        return services;
    }
}
