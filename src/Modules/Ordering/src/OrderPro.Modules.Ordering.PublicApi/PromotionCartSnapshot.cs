namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record PromotionCartSnapshot(
    Guid CartId,
    string CartRowVersion,
    IReadOnlyList<string> CouponCodes,
    IReadOnlyList<PromotionCartLine> Lines,
    IReadOnlyList<PromotionCartAppliedDiscount> AppliedDiscounts,
    bool PricingComplete = true);
