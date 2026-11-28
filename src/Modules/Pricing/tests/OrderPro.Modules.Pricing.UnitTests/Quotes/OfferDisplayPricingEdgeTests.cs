
using OrderPro.Modules.Pricing.Domain.OfferDisplayPricings;
namespace OrderPro.Modules.Pricing.UnitTests.Quotes;

public sealed class OfferDisplayPricingEdgeTests
{
    [Fact]
    public void Compute_clamps_negative_price_and_discount_to_safe_values()
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(-100m, -5m, 150m);

        Assert.Equal(0m, prices.Price);
        Assert.Equal(0m, prices.BasePrice);
        Assert.Equal(0m, prices.DiscountPrice);
        Assert.Equal(0m, prices.FinalPrice);
    }

    [Fact]
    public void Compute_rounds_tax_and_discount_consistently()
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(100.01m, 9m, 10m);

        Assert.Equal(91.75m, prices.BasePrice);
        Assert.Equal(82.58m, prices.DiscountPrice);
        Assert.Equal(90.01m, prices.FinalPrice);
    }

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(100, 100, 0)]
    [InlineData(100, 0, 100)]
    public void CurrentMargin_is_zero_when_there_is_no_discounted_margin(
        decimal listedPrice,
        decimal finalPrice,
        decimal expected)
    {
        Assert.Equal(expected, OfferDisplayPricing.CurrentMarginPercent(listedPrice, finalPrice));
    }
}
