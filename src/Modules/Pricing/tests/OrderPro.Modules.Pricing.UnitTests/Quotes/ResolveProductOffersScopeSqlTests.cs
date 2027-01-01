namespace OrderPro.Modules.Pricing.UnitTests.Quotes;

public sealed class ResolveProductOffersScopeSqlTests
{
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
                "Quotes",
                "Queries",
                "ResolveProductOffers",
                "ResolveProductOffersQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("ResolveProductOffersQueryHandler.cs not found from test output directory.");
    }

    [Fact]
    public void Scoped_offer_query_matches_product_branch_vendor_triples()
    {
        string source = PricingRepositorySource.Read("Quotes", "QuoteQueryRepository.cs", "GetScopedOffersAsync");

        Assert.Contains("OPENJSON(@Pairs)", source);
        Assert.Contains("vp.ProductId = pair.ProductId", source);
        Assert.Contains("vp.VendorBranchId = pair.VendorBranchId", source);
        Assert.Contains("vb.VendorId = pair.VendorId", source);
    }

    [Fact]
    public void Owner_and_store_branch_failures_have_distinct_skip_reasons()
    {
        string source = HandlerSource();

        Assert.Contains("product_owner_missing", source);
        Assert.Contains("no_store_vendor_branch", source);
    }

    [Fact]
    public void Owners_are_resolved_before_the_offer_query()
    {
        string source = HandlerSource();

        int owners = source.IndexOf("LookupProductsResultAsync(productIds", StringComparison.Ordinal);
        int offers = source.IndexOf("repository.GetScopedOffersAsync", StringComparison.Ordinal);
        Assert.True(owners >= 0 && offers > owners);
    }

    [Fact]
    public void Duplicate_vendor_branches_are_an_error_not_the_first_branch()
    {
        string source = HandlerSource();

        Assert.Contains("OrderableBranchAmbiguous", source);
        Assert.DoesNotContain("OrderBy(id => id).First()", source);
        Assert.Contains("offer_ambiguous", source);
    }
}
