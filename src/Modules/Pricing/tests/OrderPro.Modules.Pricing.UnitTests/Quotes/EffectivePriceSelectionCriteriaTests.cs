using OrderPro.Modules.Pricing.Infrastructure.Quotes;
using System.Text.Json;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.UnitTests.Quotes;

public sealed class EffectivePriceSelectionCriteriaTests
{
    [Fact]
    public void Single_and_bulk_sql_share_priority_window_tier_and_tie_break()
    {
        string single = EffectivePriceSql.SelectSql;
        string bulk = EffectivePriceSql.ManySql;

        Assert.Contains("p.IsActive = 1", single, StringComparison.Ordinal);
        Assert.Contains("price.IsActive = 1", bulk, StringComparison.Ordinal);
        AssertShared(single, "p");
        AssertShared(bulk, "price");
        Assert.Contains("p.MinimumQuantity <= @Quantity", single, StringComparison.Ordinal);
        Assert.Contains("price.MinimumQuantity <= req.Quantity", bulk, StringComparison.Ordinal);
        Assert.Contains("OPENJSON(@Requests)", bulk, StringComparison.Ordinal);
        Assert.Contains("CROSS APPLY", bulk, StringComparison.Ordinal);
    }

    [Fact]
    public void Bulk_request_json_uses_the_openjson_property_names()
    {
        string json = JsonSerializer.Serialize(new[] { new EffectivePriceRequest(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), 6) });

        Assert.Contains("\"VendorProductId\"", json, StringComparison.Ordinal);
        Assert.Contains("\"Quantity\":6", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Runtime_single_and_bulk_winners_need_isolated_sql()
    {
        Assert.Skip(
            "Single versus bulk VendorPrices winners are unproven: no isolated local SQL Server is configured.");
    }

    private static void AssertShared(string sql, string alias)
    {
        Assert.Contains($"{alias}.ValidFromUtc <= @AtUtc", sql, StringComparison.Ordinal);
        Assert.Contains($"{alias}.ValidUntilUtc IS NULL OR {alias}.ValidUntilUtc > @AtUtc", sql, StringComparison.Ordinal);
        Assert.Contains($"WHEN @StoreId IS NOT NULL AND {alias}.StoreId = @StoreId THEN 3", sql, StringComparison.Ordinal);
        Assert.Contains(
            $"WHEN @CustomerId IS NOT NULL AND {alias}.CustomerId = @CustomerId AND {alias}.StoreId IS NULL THEN 2",
            sql,
            StringComparison.Ordinal);
        Assert.Contains($"{alias}.CustomerId IS NULL AND {alias}.StoreId IS NULL", sql, StringComparison.Ordinal);
        Assert.Contains($"{alias}.MinimumQuantity DESC", sql, StringComparison.Ordinal);
        Assert.Contains($"{alias}.ValidFromUtc DESC", sql, StringComparison.Ordinal);
        Assert.Contains($"{alias}.Id DESC", sql, StringComparison.Ordinal);
    }
}
