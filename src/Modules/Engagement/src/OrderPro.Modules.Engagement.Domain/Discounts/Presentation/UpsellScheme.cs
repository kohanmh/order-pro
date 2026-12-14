namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record UpsellScheme(
    Guid Id,
    string Name,
    DiscountCategory Category,
    PromotionValueKind ValueKind,
    decimal Value,
    long MaximumDiscountMinorUnits,
    int MinimumQuantity,
    IReadOnlySet<Guid> ProductIds,
    IReadOnlyList<UpsellTier> Tiers,
    DateTime? EndsAtUtc = null);
