using OrderPro.BuildingBlocks.Infrastructure.Composition;
using MediatR;
using Microsoft.Extensions.Options;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Application.Deliveries.PublicApi;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;
using OrderPro.Modules.MarketingIntel.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.MarketingIntel.Infrastructure;

namespace OrderPro.Modules.MarketingIntel.Bootstrapper;

public static class MarketingIntelModule
{
    public static IServiceCollection AddMarketingIntelModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMarketingIntelApplication();
        services.AddScoped<IMarketingDeliveryApi>(provider => new MarketingDeliveryApi(
            provider.GetRequiredService<ISender>(), provider.GetRequiredService<IOptions<MarketingIntelOptions>>().Value));
        services.AddMarketingIntelInfrastructure(configuration);
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<MarketingIntelBootstrapper>());
        services.AddApiVersioningConfiguration();
        return services;
    }
}
