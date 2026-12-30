namespace OrderPro.Modules.Pricing.UnitTests.VendorBranches;

public sealed class SearchVendorBranchIdsSqlTests
{
    [Fact]
    public void Vendor_branch_id_search_matches_displayed_name_and_id()
    {
        string source = HandlerSource();
        string sql = PricingRepositorySource.Read("VendorBranches", "VendorBranchQueryRepository.cs", "SearchVendorBranchIdsAsync");
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(b.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", sql, StringComparison.Ordinal);
        Assert.Contains("LOWER(b.[Code]) LIKE N'%' + LOWER(@Search) + N'%'", sql, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), b.[Id]) LIKE N'%' + @Search + N'%'", sql, StringComparison.Ordinal);
        Assert.Contains("LOWER(ISNULL(v.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'", sql, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (200)", sql, StringComparison.Ordinal);
    }

    private static string HandlerSource()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Pricing",
                "src",
                "OrderPro.Modules.Pricing.Application",
                "VendorBranches",
                "Queries",
                "SearchVendorBranchIds",
                "SearchVendorBranchIdsQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("SearchVendorBranchIdsQueryHandler.cs not found from test output directory.");
    }
}
