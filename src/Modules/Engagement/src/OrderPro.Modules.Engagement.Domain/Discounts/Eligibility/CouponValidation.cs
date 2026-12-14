namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record CouponValidation(bool Valid, Guid? DiscountId, string Message);
