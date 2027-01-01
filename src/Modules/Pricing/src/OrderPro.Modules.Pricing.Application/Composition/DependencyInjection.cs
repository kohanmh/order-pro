using OrderPro.BuildingBlocks.Application.Composition;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Pricing.Application.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Pricing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPricingApplication(this IServiceCollection services)
    {
        services.AddModulePublicApis(System.Reflection.Assembly.GetExecutingAssembly());
        return services;
    }
}
