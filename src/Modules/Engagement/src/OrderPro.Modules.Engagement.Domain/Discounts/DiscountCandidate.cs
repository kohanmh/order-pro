using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountCandidate(
    Discount Scheme,
    IReadOnlySet<Guid> ProductIds,
    IReadOnlySet<Guid> CategoryIds,
    IReadOnlySet<Guid> CustomerIds,
    IReadOnlySet<Guid> CustomerCategoryIds,
    IReadOnlySet<Guid> StoreCategoryIds,
    IReadOnlySet<Guid> VendorIds,
    IReadOnlyList<DiscountTier> Tiers,
    IReadOnlyDictionary<Guid, int>? ProductQuantities = null)
{
    /// <summary>
    /// True when audience membership was decided for the current customer
    /// without loading the full DiscountCustomers set.
    /// </summary>
    public bool AudienceEvaluated { get; init; }

    public bool HasCustomerRestrictions { get; init; }

    public bool CustomerMatched { get; init; }
}
