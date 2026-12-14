namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountAudience(
    Guid? CustomerId,
    IReadOnlySet<Guid> CustomerCategoryIds,
    IReadOnlySet<Guid> StoreCategoryIds,
    Guid? PaymentMethodId,
    IReadOnlyList<string> CouponCodes);
