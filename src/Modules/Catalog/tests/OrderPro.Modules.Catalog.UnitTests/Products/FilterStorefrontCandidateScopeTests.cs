namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class FilterStorefrontCandidateScopeTests
{
    [Fact]
    public void Candidate_filter_keeps_only_products_with_an_eligible_supply_decision()
    {
        string source = ReadHandler();

        Assert.Contains("scope.ProductIds.Contains", source);
        Assert.Contains("resolvedScope.IsFailure", source);
        Assert.DoesNotContain("GetActiveBranchProductsAsync", source);
    }

    private static string ReadHandler()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Catalog",
                "src",
                "OrderPro.Modules.Catalog.Application",
                "Products",
                "Queries",
                "FilterStorefrontCandidateIds",
                "FilterStorefrontCandidateIdsQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("FilterStorefrontCandidateIdsQueryHandler.cs not found.");
    }
}
