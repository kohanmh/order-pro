using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record CandidateTarget(
    Candidate Candidate,
    VerifiedQuote Offer,
    int TargetQuantity,
    long UnitPriceMinorUnits,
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
    int? MaxDistinctProducts = null)
{
    internal static CandidateTargetPlan Create(Candidate candidate, CartPricePreviewResult? preview)
    {
        int target = DiscountSuggestionTargetPolicy.Resolve(
            candidate.IsExisting,
            candidate.CurrentQuantity,
            candidate.Quantity,
            preview?.SuggestedQuantity ?? 0,
            candidate.Facts.PackSize,
            candidate.Facts.MaxOrderQuantity);
        return new CandidateTargetPlan(candidate, target);
    }
}
