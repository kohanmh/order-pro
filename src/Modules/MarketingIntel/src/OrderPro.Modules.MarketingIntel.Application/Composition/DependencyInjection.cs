using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.MarketingIntel.Application.PublicApi;
using OrderPro.Modules.MarketingIntel.PublicApi.Events;
using OrderPro.Modules.MarketingIntel.PublicApi.Segments;

namespace OrderPro.Modules.MarketingIntel.Application;

public static class DependencyInjection
{
    public static void AddMarketingIntelApplication(this IServiceCollection services)
    {
        services.AddScoped<IMarketingSegmentAudienceApi, MarketingSegmentAudienceApi>();
        services.AddScoped<IMarketingEventIntakeApi, MarketingEventIntakeApi>();
    }
}
