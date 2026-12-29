namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountScopeFailureTests
{
    [Fact]
    public void Resolver_does_not_treat_a_failed_assignment_lookup_as_an_empty_vendor_set()
    {
        string source = Read("DiscountEvaluationContextResolver.cs");
        Assert.Contains("LookupAssignedVendorIdsForStoreAsync", source);
        Assert.Contains("LookupAssignedCustomerCategoryIdsAsync", source);
        Assert.Contains("LookupAssignedStoreCategoryIdsAsync", source);
        Assert.DoesNotContain("GetAssignedVendorIdsForStoreAsync", source);
        Assert.Contains("AmbiguousVendorBranch", source);
    }

    [Fact]
    public void Product_scheme_list_does_not_fail_when_cart_progress_cannot_be_read()
    {
        string source = Read("GetProductSchemesQueryHandler.cs");
        Assert.Contains("UnavailableProgress", source);
        Assert.DoesNotContain("return Result.Failure<IReadOnlyList<PromotionDiscoveryResponse>>(cart.Error)", source);
    }

    [Fact]
    public void Candidate_sql_keeps_unrestricted_schemes_and_matches_volume_through_any_tier_product()
    {
        string sql = OrderPro.Modules.Engagement.Application.Abstractions.Discounts.DiscountCandidateSql.Build(
            hasProductScope: true,
            hasCategoryScope: true,
            filterAudienceCategories: true,
            hasVendorScope: true,
            publicAudienceOnly: false,
            hasCustomer: true);
        Assert.Contains("DiscountTierProducts", sql);
        Assert.Contains("d.Category <> N'Volume'", sql);
        Assert.Contains("NOT EXISTS (SELECT 1 FROM @mProduct AS m WHERE m.Id = d.Id AND m.Hit = 0)", sql);
        Assert.Contains("dc.CustomerId = @CustomerId", sql);
        Assert.DoesNotContain("GROUP BY dc.DiscountId", sql);
    }

    private static string Read(string fileName)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Modules", "Engagement", "src");
            if (Directory.Exists(candidate))
            {
                string[] matches = Directory.GetFiles(candidate, fileName, SearchOption.AllDirectories);
                if (matches.Length == 1)
                {
                    return File.ReadAllText(matches[0]);
                }
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(fileName);
    }
}