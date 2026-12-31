namespace OrderPro.Modules.Ordering.PublicApi;

public sealed record PromotionCartAppliedDiscount(Guid DiscountId, long AmountMinorUnits);
