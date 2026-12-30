using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Pricing.Application.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Pricing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPricingApplication(this IServiceCollection services)
    {
        services.AddScoped<PricingApi>();
        services.AddScoped<IPricingQueryApi>(provider => provider.GetRequiredService<PricingApi>());
        services.AddScoped<IPricingVendorDirectoryApi>(provider => provider.GetRequiredService<PricingApi>());
        services.AddScoped<IPricingAvailabilityApi>(provider => provider.GetRequiredService<PricingApi>());
        services.AddScoped<IPricingOfferApi>(provider => provider.GetRequiredService<PricingApi>());
        services.AddScoped<IPricingCoverageApi>(provider => provider.GetRequiredService<PricingApi>());
        services.AddScoped<IPricingImportApi>(provider => provider.GetRequiredService<PricingApi>());
        return services;
    }
}
