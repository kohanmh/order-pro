using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

internal sealed record AmazingDiscountTierCandidate(
    decimal? MinQuantity,
    decimal? MaxQuantity,
    decimal MinAmount,
    decimal Value,
    string CalculationBasis = "",
    int TierOrder = 0,
    IReadOnlyList<Guid>? ProductIds = null,
    string RewardKind = "");

internal sealed record AmazingDiscountCandidate(
    Guid DiscountId,
    string Name,
    DiscountCategory Category,
    PromotionValueKind ValueKind,
    DiscountQuantityUnit QuantityUnit,
    decimal Value,
    decimal MaximumDiscountAmount,
    DateTime? EndsAtUtc,
    int MinimumQuantity,
    IReadOnlyList<decimal> TierValues,
    IReadOnlyList<AmazingDiscountTierCandidate> Tiers,
    IReadOnlyDictionary<Guid, int> ProductQuantities,
    ComboDiscountRules? ComboRules = null);


internal interface IAmazingProductCandidateQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<AmazingDiscountCandidate>> LoadAsync(DateTime now, Guid customerId,
        IReadOnlyCollection<Guid> customerCategoryIds, IReadOnlyCollection<Guid> storeCategoryIds, IReadOnlyCollection<string> couponCodes,
        Guid? vendorId, CancellationToken cancellationToken);
}