using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;

namespace OrderPro.Modules.Pricing.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Fact]
    public void Vendors_search_includes_phone()
    {
        string source = PricingRepositorySource.Read("Vendors", "VendorQueryRepository.cs", "GetAdminVendorsAsync");
        Assert.Contains(nameof(GetAdminVendorsQuery.SearchTerm), PropertyNames<GetAdminVendorsQuery>());
        Assert.Contains("v.Name LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("v.Phone LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("@IsActive IS NULL OR v.IsActive = @IsActive", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY v.[Name] ASC", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Vendor_products_search_includes_vendor_and_branch_names()
    {
        string source = PricingRepositorySource.Read("VendorProducts", "VendorProductQueryRepository.cs", "GetAdminVendorProductsAsync");
        Assert.Contains("LOWER(ISNULL(v.Name, '')) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(b.Name, '')) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("p.VendorSku LIKE '%' + @Search + '%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND p.ProductId IN @ProductIds", source, StringComparison.Ordinal);
        Assert.Contains("@VendorId IS NULL OR b.VendorId = @VendorId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Vendor_prices_search_product_customer_and_store_names_before_paging()
    {
        string source = Source("VendorPrices", "Queries", "GetAdminVendorPrices", "GetAdminVendorPricesQueryHandler.cs");
        string sql = PricingRepositorySource.Read("VendorPrices", "VendorPriceQueryRepository.cs", "GetAdminVendorPricesAsync");
        string predicates = PricingRepositorySource.Read("VendorPrices", "VendorPriceQueryRepository.cs", "GetAdminVendorPriceHistoryAsync");
        sql += predicates;
        Assert.Contains(nameof(GetAdminVendorPricesQuery.SearchTerm), PropertyNames<GetAdminVendorPricesQuery>());
        Assert.Contains("SearchProductIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND vp.ProductId IN @ProductIds", sql, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND p.CustomerId IN @CustomerIds", sql, StringComparison.Ordinal);
        Assert.Contains("@HasStoreMatch = 1 AND p.StoreId IN @StoreIds", sql, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {FromAndWhere}", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY p.ValidFromUtc DESC, p.MinimumQuantity DESC", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Coverage_list_searches_after_existing_active_filters()
    {
        Assert.Contains(nameof(GetBranchCoverageQuery.SearchTerm), PropertyNames<GetBranchCoverageQuery>());

        string coverage = Source("VendorBranches", "Queries", "GetBranchCoverage", "GetBranchCoverageQueryHandler.cs");

        Assert.Contains("b.Id = @BranchId OR b.PublishedCoverage IS NOT NULL", PricingRepositorySource.Read("VendorBranches", "VendorBranchQueryRepository.cs", "GetBranchCoverageAsync"), StringComparison.Ordinal);
        Assert.Contains("row.Name.Contains(term", coverage, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", coverage, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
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
