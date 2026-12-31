using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;

public interface IMarketingIntelAudience
{
    Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(
        Guid segmentId,
        string accessToken,
        CancellationToken cancellationToken = default);
}
