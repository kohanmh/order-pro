using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;

public interface IMarketingIntelAudience
{
    Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(
        Guid segmentId,
        string accessToken,
        CancellationToken cancellationToken = default);
}

public sealed class MarketingIntelClientOptions
{
    public const string SectionName = "Engagement:MarketingIntel";

    public string BaseUrl { get; init; } = string.Empty;
}
