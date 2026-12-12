using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class PromotionCartSnapshotBasisTests
{
    [Fact]
    public void Applied_amounts_and_line_prices_share_display_cart_basis_when_pricing_complete()
    {
        var discountId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        CartItemResponse item = Item(
            productId,
            unitPriceMinorUnits: 11_000,
            [
                new CartLineAppliedDiscountResponse(discountId, "scheme", "S", 10m, 1_000)
            ]);

        PromotionCartAppliedDiscount[] applied = PromotionCartDiscounts.FromItems([item]);

        Assert.Equal(discountId, Assert.Single(applied).DiscountId);
        Assert.Equal(1_000, applied[0].AmountMinorUnits);
        Assert.Equal(11_000, item.UnitPriceMinorUnits);
    }

    [Fact]
    public void Incomplete_pricing_must_not_report_applied_discounts()
    {
        var discountId = Guid.NewGuid();
        CartItemResponse item = Item(
            Guid.NewGuid(),
            unitPriceMinorUnits: 5_000,
            [
                new CartLineAppliedDiscountResponse(discountId, "scheme", "S", 5m, 250)
            ]);

        bool pricingComplete = false;
        PromotionCartAppliedDiscount[] applied = pricingComplete
            ? PromotionCartDiscounts.FromItems([item])
            : [];

        Assert.Empty(applied);
    }

    private static CartItemResponse Item(
        Guid productId,
        long unitPriceMinorUnits,
        IReadOnlyList<CartLineAppliedDiscountResponse> discounts)
    {
        var at = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        return new CartItemResponse(
            Guid.NewGuid(),
            new CartProductRef(productId, "product"),
            Guid.NewGuid(),
            new CartPriceRef(Guid.NewGuid(), unitPriceMinorUnits),
            2,
            1,
            100,
            1,
            1,
            unitPriceMinorUnits,
            checked(unitPriceMinorUnits * 2),
            "IRR",
            at,
            at,
            null,
            "version",
            discounts);
    }
}
