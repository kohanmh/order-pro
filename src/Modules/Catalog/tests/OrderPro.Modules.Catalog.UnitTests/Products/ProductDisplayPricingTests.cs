
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductDisplayPricingTests
{
    [Fact]
    public void Example_900000_tax_5_discount_7()
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(900_000m, 5m, 7m);

        Assert.Equal(900_000m, prices.Price);
        Assert.Equal(857_142.86m, prices.BasePrice);
        Assert.Equal(797_142.86m, prices.DiscountPrice);
        Assert.Equal(837_000.00m, prices.FinalPrice);
    }

    [Fact]
    public void Tax_inclusive_list_price_is_split_then_discounted_then_taxed()
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(11_000m, 10m, 10m);

        Assert.Equal(11_000m, prices.Price);
        Assert.Equal(10_000m, prices.BasePrice);
        Assert.Equal(9_000m, prices.DiscountPrice);
        Assert.Equal(9_900m, prices.FinalPrice);
    }

    [Fact]
    public void Missing_tax_keeps_list_price_as_base()
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(10_000m, 0m, 10m);

        Assert.Equal(10_000m, prices.Price);
        Assert.Equal(10_000m, prices.BasePrice);
        Assert.Equal(9_000m, prices.DiscountPrice);
        Assert.Equal(9_000m, prices.FinalPrice);
    }

    [Fact]
    public void Missing_discount_only_strips_and_reapplies_tax()
    {
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(11_000m, 10m, 0m);

        Assert.Equal(11_000m, prices.Price);
        Assert.Equal(10_000m, prices.BasePrice);
        Assert.Equal(10_000m, prices.DiscountPrice);
        Assert.Equal(11_000m, prices.FinalPrice);
    }

    [Fact]
    public void Tax_inclusive_1170000_at_7_percent_keeps_final_equal_to_listed()
    {
        // Regression: 0dp exclusive net (1,093,458) + tax invented final 1,170,000.06.
        ProductDisplayPrices prices = ProductDisplayPricing.Compute(1_170_000m, 7m, 0m);

        Assert.Equal(1_170_000m, prices.Price);
        Assert.Equal(1_093_457.94m, prices.BasePrice);
        Assert.Equal(1_093_457.94m, prices.DiscountPrice);
        Assert.Equal(1_170_000.00m, prices.FinalPrice);
    }
}
