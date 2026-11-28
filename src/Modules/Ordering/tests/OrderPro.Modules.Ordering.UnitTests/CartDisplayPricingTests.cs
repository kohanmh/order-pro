using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartDisplayPricingTests
{
    [Fact]
    public void Example_900000_tax_5_discount_7()
    {
        CartDisplayPrices prices = CartDisplayPricing.Compute(900_000m, 5m, 7m);

        Assert.Equal(900_000m, prices.Price);
        Assert.Equal(857_143m, prices.BasePrice);
        Assert.Equal(797_143m, prices.DiscountPrice);
        Assert.Equal(837_000m, prices.FinalPrice);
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

    [Fact]
    public void Line_with_tax_inclusive_list_and_absolute_ceiling_matches_checkout()
    {
        // 8M inclusive × 7, 5% tax, 5M exclusive ceiling → checkout payable 50,750,003
        CartDisplayPrices line = CartDisplayPricing.ComputeLine(8_000_000m, 7, 5m, 5_000_000m);

        Assert.Equal(56_000_000m, line.Price);
        Assert.Equal(53_333_336m, line.BasePrice);
        Assert.Equal(48_333_336m, line.DiscountPrice);
        Assert.Equal(50_750_003m, line.FinalPrice);

        CartDisplayPrices unit = CartDisplayPricing.ToUnit(line, 7);
        Assert.Equal(8_000_000m, unit.Price);
        Assert.Equal(7_619_048m, unit.BasePrice);
        Assert.Equal(6_904_762.29m, unit.DiscountPrice);
        Assert.Equal(7_250_000.43m, unit.FinalPrice);

        Assert.Equal(9m, CartMarginPercents.Current(8_000_000m, unit.FinalPrice));
        Assert.Equal(11m, CartMarginPercents.Max(11m, 9m));

        CartPriceRef priceRef = CartPriceRefs.FromLineDiscount(
            Guid.NewGuid(),
            listedMinorUnits: 8_000_000,
            quantity: 7,
            taxPercent: 5m,
            lineDiscountAmount: 5_000_000m,
            maxMarginPercent: 11m);
        Assert.Equal(unit.FinalPrice, priceRef.FinalPrice);
        Assert.Equal(50_750_003m, priceRef.TotalAmount);
    }

    [Fact]
    public void Tax_inclusive_1170000_at_7_percent_keeps_final_equal_to_listed()
    {
        CartDisplayPrices prices = CartDisplayPricing.Compute(1_170_000m, 7m, 0m);

        Assert.Equal(1_170_000m, prices.Price);
        Assert.Equal(1_093_458m, prices.BasePrice);
        Assert.Equal(1_093_458m, prices.DiscountPrice);
        Assert.Equal(1_170_000m, prices.FinalPrice);
    }

    [Fact]
    public void Future_tier_margin_does_not_reduce_current_item_prices()
    {
        CartPriceRef price = CartPriceRefs.FromLineDiscount(
            Guid.NewGuid(),
            listedMinorUnits: 7_000_000,
            quantity: 4,
            taxPercent: 0m,
            lineDiscountAmount: 0m,
            maxMarginPercent: 10m);

        Assert.Equal(7_000_000, price.Price);
        Assert.Equal(7_000_000m, price.BasePrice);
        Assert.Equal(7_000_000m, price.DiscountPrice);
        Assert.Equal(7_000_000m, price.FinalPrice);
        Assert.Equal(28_000_000m, price.TotalAmount);
        Assert.Equal(10m, price.MaxMarginPercent);
        Assert.Equal(0m, price.CurrentMarginPercent);
    }
}
