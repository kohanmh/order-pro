using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.PublicApi.Segments;

public interface IMarketingSegmentAudienceApi
{
    Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(Guid segmentId, CancellationToken cancellationToken);
}