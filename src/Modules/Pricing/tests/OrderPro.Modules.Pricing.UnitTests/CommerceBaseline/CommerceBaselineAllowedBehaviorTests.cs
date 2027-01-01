using OrderPro.Modules.Pricing.Infrastructure.Quotes;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Domain.OfferDisplayPricings;

namespace OrderPro.Modules.Pricing.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedBehaviorTests
{
    [Fact]
    public void Effective_price_sql_prefers_store_then_customer_then_public_and_ignores_inactive_windows()
    {
        string sql = EffectivePriceSql.SelectSql;

        Assert.Contains("p.IsActive = 1", sql, StringComparison.Ordinal);
        Assert.Contains("p.ValidFromUtc <= @AtUtc", sql, StringComparison.Ordinal);
        Assert.Contains("p.ValidUntilUtc IS NULL OR p.ValidUntilUtc > @AtUtc", sql, StringComparison.Ordinal);
        Assert.Contains("p.MinimumQuantity <= @Quantity", sql, StringComparison.Ordinal);
        Assert.Contains("WHEN @StoreId IS NOT NULL AND p.StoreId = @StoreId THEN 3", sql, StringComparison.Ordinal);
        Assert.Contains("WHEN @CustomerId IS NOT NULL AND p.CustomerId = @CustomerId AND p.StoreId IS NULL THEN 2", sql, StringComparison.Ordinal);
        Assert.Contains("p.MinimumQuantity DESC", sql, StringComparison.Ordinal);
        Assert.Contains("p.ValidFromUtc DESC", sql, StringComparison.Ordinal);
        Assert.Contains("p.Id DESC", sql, StringComparison.Ordinal);
        Assert.Contains("p.CustomerId IS NULL AND p.StoreId IS NULL", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Display_pricing_keeps_tax_inclusive_1000_at_10_percent_without_discount_drift()
    {
        OfferDisplayPrices prices = OfferDisplayPricing.Compute(
            CommerceBaselineFixtures.ListedGross1000,
            CommerceBaselineFixtures.Tax10,
            0m);

        Assert.Equal(1000m, prices.Price);
        Assert.Equal(909.09m, prices.BasePrice);
        Assert.Equal(1000m, prices.FinalPrice);
    }
}
