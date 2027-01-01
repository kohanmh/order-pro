namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

public sealed record AmazingCartonVolumeTierResponse(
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
    IReadOnlyList<AmazingCartonVolumeTierProductResponse>? Products = null);

public sealed record AmazingCartonVolumeTierProductResponse(
    Guid ProductId,
    int? MinQuantity,
    int? MaxQuantity,
    bool IsRequired);

public sealed record AmazingCartonVolumeCandidateResponse(
    Guid DiscountId,
    string Name,
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<AmazingCartonVolumeTierResponse> Tiers,
    bool IsPercentReward = true);

public sealed record AmazingProductCandidatesResponse(
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<AmazingComboCandidateResponse> ComboCandidates,
    IReadOnlyList<AmazingCartonVolumeCandidateResponse> CartonVolumeCandidates,
    int Page = 1,
    int PageSize = 10,
    int TotalCount = 0,
    bool HasNextPage = false,
    IReadOnlyList<AmazingCartonVolumeCandidateResponse>? PieceVolumeCandidates = null,
    IReadOnlyList<AmazingCartonVolumeCandidateResponse>? RialVolumeCandidates = null);

public sealed record AmazingComboCandidateResponse(
    Guid DiscountId,
    string Name,
    IReadOnlyList<AmazingComboProductResponse> Products,
    int? MinimumDistinctProducts = null,
    int? MaximumDistinctProducts = null);

public sealed record AmazingComboProductResponse(
    Guid ProductId, int Quantity, bool IsRequired = true, bool IsExact = true);
