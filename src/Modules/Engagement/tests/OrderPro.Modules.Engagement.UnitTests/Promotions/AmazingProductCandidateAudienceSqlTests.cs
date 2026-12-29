using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class AmazingProductCandidateAudienceSqlTests
{
    [Fact]
    public void Candidate_selection_does_not_scan_discount_customers()
    {
        string source = ReadLoaderSource();

        Assert.Contains("FROM [engagement].DiscountCustomers AS dc", source);
        Assert.Contains("dc.CustomerId = @CustomerId", source);
        Assert.Contains("@HasCustomer = 0", source);
        Assert.DoesNotContain("GROUP BY dc.DiscountId", source);
        Assert.DoesNotContain("LoadCustomerAudienceAsync", source);
        Assert.Contains("DiscountVendors", source);
        Assert.DoesNotContain("IX_DiscountCustomers_", source);
    }

    [Fact]
    public void Restricted_scheme_is_not_eligible_when_the_customer_is_absent()
    {
        var restricted = Guid.NewGuid();
        var publicScheme = Guid.NewGuid();
        IReadOnlyDictionary<Guid, bool> audience = new Dictionary<Guid, bool>
        {
            [restricted] = false
        };

        Assert.False(DiscountAudienceClassification.IsEligible(audience, restricted));
        Assert.True(DiscountAudienceClassification.IsEligible(audience, publicScheme));
        Assert.True(DiscountAudienceClassification.IsPublic(audience, publicScheme));
    }

    private static string ReadLoaderSource()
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
                "Promotions",
                "Queries",
                "GetAmazingProductCandidates",
                "AmazingProductCandidateLoader.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("AmazingProductCandidateLoader.cs not found from test output directory.");
    }
}
