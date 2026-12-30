namespace OrderPro.Modules.Engagement.PublicApi;

public sealed record EngagementCartonVolumeTier(
    decimal? MinQuantity,
    decimal? MaxQuantity,
    decimal MinAmount,
    decimal Value,
    IReadOnlyList<Guid>? ProductIds = null,
    string? CalculationBasis = null,
    int TierOrder = 0,
    string? RewardKind = null,
    Guid TierId = default,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    decimal? MinCartons = null,
    decimal? MaxCartons = null,
    decimal? MaxAmount = null,
    byte RewardScope = 0,
    IReadOnlyList<EngagementCartonVolumeTierProduct>? Products = null);

public sealed record EngagementCartonVolumeTierProduct(
    Guid ProductId,
    int? MinQuantity,
    int? MaxQuantity,
    bool IsRequired);

public sealed record EngagementCartonVolumeCandidate(
    Guid DiscountId,
    string Name,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<EngagementCartonVolumeTier> Tiers,
    bool IsPercentReward = true);

public sealed record EngagementComboProductRequirement(
    Guid ProductId, int Quantity, bool IsRequired = true, bool IsExact = true);

public sealed record EngagementComboCandidate(
    Guid DiscountId,
    string Name,
    IReadOnlyList<EngagementComboProductRequirement> Products,
    int? MinimumDistinctProducts = null,
    int? MaximumDistinctProducts = null);

public sealed record EngagementAmazingCandidatesResult(
    bool Succeeded,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<EngagementComboCandidate> ComboCandidates,
    IReadOnlyList<EngagementCartonVolumeCandidate> CartonVolumeCandidates,
    IReadOnlyList<EngagementCartonVolumeCandidate>? PieceVolumeCandidates = null,
    IReadOnlyList<EngagementCartonVolumeCandidate>? RialVolumeCandidates = null)
{
    public static EngagementAmazingCandidatesResult Failed() =>
        new(false, [], [], []);
}

public sealed record EngagementQuoteAlternative(
    Guid Key,
    IReadOnlyList<EngagementCartPriceLine> Lines);

public sealed record EngagementQuoteAlternativeResult(
    Guid Key,
    EngagementCartQuote Quote);

public sealed record EngagementQuoteAlternativesResult(
    bool Succeeded,
    IReadOnlyList<EngagementQuoteAlternativeResult> Alternatives,
    string? ErrorCode = null,
    string? FailureReason = null)
{
    public static EngagementQuoteAlternativesResult Failed(
        string? errorCode = null,
        string? failureReason = null) =>
        new(false, [], errorCode, failureReason);
}
