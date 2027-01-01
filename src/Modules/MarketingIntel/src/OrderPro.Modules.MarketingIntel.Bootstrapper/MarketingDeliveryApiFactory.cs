using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Application.Deliveries.PublicApi;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;

namespace OrderPro.Modules.MarketingIntel.Bootstrapper;

internal sealed class MarketingDeliveryApiFactory : IModulePublicApiFactory<IMarketingDeliveryApi>
{
    public static IMarketingDeliveryApi Create(IServiceProvider provider) =>
        new MarketingDeliveryApi(provider.GetRequiredService<ISender>(),
            provider.GetRequiredService<IOptions<MarketingIntelOptions>>().Value);
}
