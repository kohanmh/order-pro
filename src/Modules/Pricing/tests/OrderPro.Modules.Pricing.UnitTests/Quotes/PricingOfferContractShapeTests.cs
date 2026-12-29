namespace OrderPro.Modules.Pricing.UnitTests.Quotes;

public sealed class PricingOfferContractShapeTests
{
    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine([dir.FullName, .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"Source not found: {Path.Combine(relativeParts)}");
    }

    private static string PricingApplication(params string[] parts) =>
        Source(
        [
            "src", "Modules", "Pricing", "src", "OrderPro.Modules.Pricing.Application", .. parts
        ]);

    [Fact]
    public void ResolveProductOffers_has_no_legacy_branch_list_fallback()
    {
        string source = PricingApplication(
            "Quotes", "Queries", "ResolveProductOffers", "ResolveProductOffersQueryHandler.cs");

        Assert.DoesNotContain("Legacy Customers payload", source);
        Assert.DoesNotContain("IN @Allowed", source);
        Assert.Contains("OrderableBranchVendorMappingMissing", source);
    }

    [Fact]
    public void Inactive_products_are_not_orderable()
    {
        string source = PricingApplication(
            "Quotes", "Queries", "ResolveProductOffers", "ResolveProductOffersQueryHandler.cs");

        Assert.Contains("product_inactive", source);
        Assert.Contains("x.IsActive", source);
    }

    [Fact]
    public void Product_offers_reject_payload_without_vendor_mapping()
    {
        string source = PricingApplication(
            "Quotes", "Queries", "ResolveProductOffers", "ResolveProductOffersQueryHandler.cs");

        Assert.Contains("GetOrderableBranchesAsync", source);
        Assert.Contains("OrderableBranchVendorMappingMissing", source);
        Assert.DoesNotContain("ICustomersClient", source);
        Assert.DoesNotContain("AccessToken", source);
    }

    [Fact]
    public void Single_quote_reuses_owner_lookup_for_base_price()
    {
        string source = PricingApplication(
            "Quotes", "Queries", "ResolveVerifiedOfferQuote", "ResolveVerifiedOfferQuoteQueryHandler.cs");

        Assert.DoesNotContain("TryGetBasePriceAsync", source);
        Assert.Contains("ownerProduct is { BasePrice: > 0 }", source);
    }

    [Fact]
    public void Bulk_quotes_use_one_catalog_lookup()
    {
        string source = PricingApplication(
            "Quotes", "Queries", "ResolveVerifiedOfferQuotes", "ResolveVerifiedOfferQuotesQueryHandler.cs");

        int lookups = source.Split("LookupProductsResultAsync").Length - 1;
        Assert.Equal(1, lookups);
        Assert.DoesNotContain("LookupProductsAsync(", source);
    }

    [Fact]
    public void Bulk_effective_prices_group_sql_and_batch_base_prices()
    {
        string source = PricingApplication(
            "Quotes", "Queries", "ResolveBulkEffectivePrices", "ResolveBulkEffectivePricesQueryHandler.cs");

        Assert.Contains("EffectivePriceSql.ResolveManyAsync", source);
        Assert.Contains("catalogApi.LookupProductsAsync", source);
        Assert.DoesNotContain("TryGetBasePriceAsync", source);
        Assert.DoesNotContain("EffectivePriceSql.ResolveAsync", source);
    }

    [Fact]
    public void Active_branch_offers_are_owner_filtered()
    {
        string products = PricingApplication(
            "VendorBranches", "Queries", "GetActiveBranchProducts", "GetActiveBranchProductsQueryHandler.cs");
        string ids = PricingApplication(
            "VendorBranches", "Queries", "GetActiveBranchProductIds", "GetActiveBranchProductIdsQueryHandler.cs");

        Assert.Contains("LookupProductsAsync", products);
        Assert.Contains("ownerId == product.VendorId", products);
        Assert.Contains("LookupProductsAsync", ids);
        Assert.Contains("ownerId == row.VendorId", ids);
    }
}
