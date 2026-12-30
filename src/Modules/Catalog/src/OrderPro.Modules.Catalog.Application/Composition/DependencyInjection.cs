using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Application.PublicApi;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Catalog.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services)
    {
        services.AddScoped<CatalogApi>();
        services.AddScoped<ICatalogQueryApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogProductDirectoryApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogProductAccessApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogPromotionApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogImportApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogLookupApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogIntelligenceApi>(sp => sp.GetRequiredService<CatalogApi>());
        services.AddScoped<ICatalogStorefrontApi, CatalogStorefrontApi>();
        return services;
    }
}
