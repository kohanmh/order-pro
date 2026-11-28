
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountCapacityTests
{
    [Fact]
    public void Reserve_commit_and_release_enforce_usage_and_quantity_quota()
    {
        Discount discount = Discount.Create(
            "Limited",
            "LIMITED",
            DiscountCategory.Product,
            PromotionValueKind.Percent,
            10m,
            0m,
            0m,
            0,
            false,
            false,
            1,
            1,
            null,
            null,
            new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc)).Value;
        Assert.True(discount.ConfigureCapacity(2).IsSuccess);

        Assert.True(discount.Reserve(2).IsSuccess);
        Assert.False(discount.HasReservableCapacity(1));
        Assert.True(discount.CommitReservation(2).IsSuccess);
        Assert.Equal(1, discount.UsageCount);
        Assert.Equal(2, discount.DiscountedQuantity);
        Assert.True(discount.Reserve(1).IsFailure);
    }

    [Fact]
    public void Coupon_validation_rejects_missing_and_expired_codes()
    {
        var now = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        Discount active = Discount.Create("Welcome", "WELCOME", DiscountCategory.Cart, PromotionValueKind.Percent, 10m, 0m, 0m, 0, false, true, 1, 0, now.AddMinutes(-1), now.AddMinutes(10), now).Value;
        Discount expired = Discount.Create("Old", "OLD", DiscountCategory.Cart, PromotionValueKind.Percent, 10m, 0m, 0m, 0, false, true, 1, 0, now.AddHours(-2), now.AddHours(-1), now.AddHours(-2)).Value;

        Assert.False(CouponValidationPolicy.Validate(null, [active], now).Valid);
        Assert.True(CouponValidationPolicy.Validate(" welcome ", [active], now).Valid);
        Assert.False(CouponValidationPolicy.Validate("OLD", [expired], now).Valid);
    }
}
