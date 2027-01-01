using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.PublicApi.Events;

public interface IMarketingEventIntakeApi
{
    Task<Result<Guid>> TrackServerEventAsync(ServerCustomerEvent request, CancellationToken cancellationToken);
}
