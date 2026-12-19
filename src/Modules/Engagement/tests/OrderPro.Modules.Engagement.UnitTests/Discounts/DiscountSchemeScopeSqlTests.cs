namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountSchemeScopeSqlTests
{
    private static string LoaderSource()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Engagement",
                "src",
                "OrderPro.Modules.Engagement.Application",
                "Abstractions",
                "Discounts",
                "DiscountSchemeLoader.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("DiscountSchemeLoader.cs not found from test output directory.");
    }

    [Fact]
    public void Scope_prefilter_covers_every_targeting_dimension()
    {
        string source = LoaderSource();

        Assert.Contains("LoadScopedCandidateIdsAsync", source);
        Assert.Contains("DiscountProducts", source);
        Assert.Contains("DiscountCatalogCategories", source);
        Assert.Contains("DiscountCustomers", source);
        Assert.Contains("DiscountCustomerCategories", source);
        Assert.Contains("DiscountStoreCategories", source);
        Assert.Contains("DiscountVendors", source);
    }

    [Fact]
    public void Scope_prefilter_keeps_unrestricted_discounts()
    {
        string source = LoaderSource();

        // Each dimension must survive when the discount has no rows in it.
        Assert.Contains("NOT EXISTS (SELECT 1 FROM [engagement].DiscountProducts", source);
        Assert.Contains("GROUP BY dc.DiscountId", source);
        Assert.DoesNotContain("FROM [engagement].DiscountCustomers AS t", source);
        Assert.Contains("NOT EXISTS (SELECT 1 FROM [engagement].DiscountVendors", source);
    }
}
