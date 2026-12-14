namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class PaymentCondition
{
    public static bool Excludes(Discount discount, DiscountAudience audience) =>
        discount.Category == DiscountCategory.Payment
        && audience.PaymentMethodId != discount.PaymentMethodId;
}
