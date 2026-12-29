namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CandidateTargetPlan(
    Candidate Candidate,
    int TargetQuantity,
    Guid? CartonDiscountId = null,
    string? CartonDiscountName = null,
    decimal? CurrentCartonShare = null,
    decimal? TargetCartonShare = null,
    decimal? TierPercent = null,
    long? TierFixedAmountMinorUnits = null,
    Guid? TierId = null,
    string? CalculationBasis = null,
    string? RewardKind = null,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null);
