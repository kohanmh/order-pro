using OrderPro.Modules.Pricing.Domain.Quotes;

namespace OrderPro.Modules.Pricing.UnitTests.Quotes;

public sealed class OfferDisplayPricingTests
{
    [Fact]
    public void Compute_applies_tax_discount_and_margins_like_catalog_cart()
    {
        // listed 9_000_000 tax-inclusive, 5% tax, 11% discount on net base
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(
            listedPrice: 9_000_000m,
            taxPercent: 5m,
            discountPercent: 11m,
            schemeMaxMarginPercent: 11m);

        Assert.Equal(9_000_000m, prices.Price);
        Assert.Equal(8_571_428.57m, prices.BasePrice);
        Assert.Equal(7_628_571.43m, prices.DiscountPrice);
        Assert.Equal(8_010_000.00m, prices.FinalPrice);
        Assert.Equal(11m, prices.MaxMarginPercent);
        Assert.Equal(11m, prices.CurrentMarginPercent);
    }

    [Fact]
    public void Compute_without_tax_or_discount_keeps_listed_as_final()
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(7_000_000m, 0m, 0m);

        Assert.Equal(7_000_000m, prices.Price);
        Assert.Equal(7_000_000m, prices.BasePrice);
        Assert.Equal(7_000_000m, prices.DiscountPrice);
        Assert.Equal(7_000_000m, prices.FinalPrice);
        Assert.Equal(0m, prices.CurrentMarginPercent);
        Assert.Equal(0m, prices.MaxMarginPercent);
    }

    [Fact]
    public void Tax_inclusive_1170000_at_7_percent_matches_catalog_final()
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(1_170_000m, 7m, 0m);

        Assert.Equal(1_170_000m, prices.Price);
        Assert.Equal(1_093_457.94m, prices.BasePrice);
        Assert.Equal(1_093_457.94m, prices.DiscountPrice);
        Assert.Equal(1_170_000.00m, prices.FinalPrice);
    }

    [Fact]
    public void MaxMargin_is_at_least_current()
    {
        Assert.Equal(12m, OfferDisplayPricing.MaxMarginPercent(10m, 12m));
        Assert.Equal(11m, OfferDisplayPricing.MaxMarginPercent(11m, 9m));
    }

    [Fact]
    public void Sell_1300000_tax_7_discount_10_matches_catalog_payable()
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(1_300_000m, 7m, 10m);

        Assert.Equal(1_170_000.00m, prices.FinalPrice);
        Assert.Equal(0m, prices.FinalPrice - 1_170_000.00m);
    }
}
