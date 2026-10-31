using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartDisplayPricingTests
{
    [Fact]
    public void Example_900000_tax_5_discount_7()
    {
        CartDisplayPrices prices = CartDisplayPricing.Compute(900_000m, 5m, 7m);

        Assert.Equal(900_000m, prices.Price);
        Assert.Equal(857_142.86m, prices.BasePrice);
        Assert.Equal(797_142.86m, prices.DiscountPrice);
        Assert.Equal(837_000.00m, prices.FinalPrice);
    }

    [Fact]
    public void Tax_inclusive_list_price_is_split_then_discounted_then_taxed()
    {
        CartDisplayPrices prices = CartDisplayPricing.Compute(11_000m, 10m, 10m);

        Assert.Equal(11_000m, prices.Price);
        Assert.Equal(10_000m, prices.BasePrice);
        Assert.Equal(9_000m, prices.DiscountPrice);
        Assert.Equal(9_900m, prices.FinalPrice);
    }

    [Fact]
    public void Line_totals_multiply_unit_display_prices_by_quantity()
    {
        CartDisplayPrices unit = CartDisplayPricing.Compute(11_000m, 10m, 10m);
        var item = new CartItemResponse(
            Guid.NewGuid(),
            new CartProductRef(Guid.NewGuid(), "آبمیوه"),
            Guid.NewGuid(),
            new CartPriceRef(Guid.NewGuid(), 11_000, unit.BasePrice, unit.DiscountPrice, unit.FinalPrice),
            2,
            1,
            0,
            1,
            1,
            11_000,
            22_000,
            "IRR",
            DateTime.UtcNow,
            DateTime.UtcNow,
            null,
            "AQID");

        CartDisplayPrices totals = CartDisplayTotals.Sum([item]);

        Assert.Equal(22_000m, totals.Price);
        Assert.Equal(20_000m, totals.BasePrice);
        Assert.Equal(18_000m, totals.DiscountPrice);
        Assert.Equal(19_800m, totals.FinalPrice);
    }
}
