using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineDesiredRuleGapTests
{
    [Fact]
    public void Diagnostic_equal_priority_prices_need_runtime_sql_to_prove_id_tiebreak()
    {
        Assert.Skip(
            "SQL runtime tie-break for equal-priority VendorPrices is blocked: no isolated local SQL Server is configured.");
        Assert.Contains("p.Id DESC", EffectivePriceSql.SelectSql, StringComparison.Ordinal);
    }

    [Fact]
    public void Diagnostic_incomplete_catalog_lookup_must_not_become_an_empty_owner_map()
    {
        string source = ReadRelative(
            "src",
            "Modules",
            "Catalog",
            "src",
            "OrderPro.Modules.Catalog.Infrastructure",
            "PublicApi",
            "CatalogApi.cs");

        int lookup = source.IndexOf("LookupProductsAsync", StringComparison.Ordinal);
        Assert.True(lookup >= 0);
        string slice = source[lookup..Math.Min(source.Length, lookup + 900)];
        Assert.DoesNotContain("return [];", slice, StringComparison.Ordinal);
    }

    private static string ReadRelative(params string[] parts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine([dir.FullName, .. parts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(string.Join('/', parts) + " not found from test output directory.");
    }
}
