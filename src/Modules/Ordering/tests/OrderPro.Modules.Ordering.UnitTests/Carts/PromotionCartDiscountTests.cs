using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class PromotionCartDiscountTests
{
    [Fact]
    public void Applied_amount_sums_only_quoted_allocations_for_the_same_discount()
    {
        var target = Guid.NewGuid();
        var other = Guid.NewGuid();
        CartItemResponse[] items =
        [
            Item([
                new CartLineAppliedDiscountResponse(target, "target", "A", 4m, 100),
                new CartLineAppliedDiscountResponse(other, "other", "B", 2m, 20)
            ]),
            Item([
                new CartLineAppliedDiscountResponse(target, "target", "A", 4m, 50)
            ])
        ];

        PromotionCartAppliedDiscount[] result = PromotionCartDiscounts.FromItems(items);

        Assert.Equal(150, Assert.Single(result, discount => discount.DiscountId == target).AmountMinorUnits);
        Assert.Equal(20, Assert.Single(result, discount => discount.DiscountId == other).AmountMinorUnits);
    }

    private static CartItemResponse Item(IReadOnlyList<CartLineAppliedDiscountResponse> discounts)
    {
        var product = Guid.NewGuid();
        var at = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        return new CartItemResponse(
            Guid.NewGuid(), new CartProductRef(product, "product"), Guid.NewGuid(),
            new CartPriceRef(Guid.NewGuid(), 1_000), 1, 1, 100, 1, 1,
            1_000, 1_000, "IRR", at, at, null, "version", discounts);
    }
}
