namespace OrderPro.Modules.Pricing.UnitTests.VendorProducts;

public sealed class AdminVendorProductSearchSqlTests
{
    [Fact]
    public void Admin_list_search_uses_catalog_product_ids_for_name_matches()
    {
        string source = HandlerSource(
            "VendorProducts",
            "Queries",
            "GetAdminVendorProducts",
            "GetAdminVendorProductsQueryHandler.cs");
        string sql = PricingRepositorySource.Read("VendorProducts", "VendorProductQueryRepository.cs", "GetAdminVendorProductsAsync");

        Assert.Contains("SearchProductIdsAsync(term", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND p.ProductId IN @ProductIds", sql, StringComparison.Ordinal);
        Assert.Contains("p.VendorSku LIKE '%' + @Search + '%'", sql, StringComparison.Ordinal);
        Assert.Contains("@HasSearch = 0", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Admin_typeahead_search_uses_catalog_product_ids_for_name_matches()
    {
        string source = HandlerSource(
            "VendorProducts",
            "Queries",
            "SearchAdminVendorProducts",
            "SearchAdminVendorProductsQueryHandler.cs");
        string sql = PricingRepositorySource.Read("VendorProducts", "VendorProductQueryRepository.cs", "SearchAdminVendorProductsAsync");

        Assert.Contains("SearchProductIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND p.[ProductId] IN @ProductIds", sql, StringComparison.Ordinal);
        Assert.Contains("@HasSearch = 0", sql, StringComparison.Ordinal);
    }

    private static string HandlerSource(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Pricing", "src", "OrderPro.Modules.Pricing.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
