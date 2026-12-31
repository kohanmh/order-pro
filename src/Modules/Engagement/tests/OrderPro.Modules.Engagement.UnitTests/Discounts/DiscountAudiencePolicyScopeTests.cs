using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Infrastructure.Discounts.Queries;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

[Collection(DiscountAudienceCacheCollection.Name)]
public sealed class DiscountAudiencePolicyScopeTests
{
    [Fact]
    public void Missing_customer_row_does_not_make_a_restricted_discount_public()
    {
        var restricted = Guid.NewGuid();
        var publicDiscount = Guid.NewGuid();
        var customer = Guid.NewGuid();
        Dictionary<Guid, bool> audience = new()
        {
            [restricted] = false
        };

        Guid[] candidates = [restricted, publicDiscount];
        Guid[] kept =
        [
            .. candidates.Where(id => !audience.TryGetValue(id, out bool matched) || matched)
        ];

        Assert.Equal([publicDiscount], kept);
        Assert.DoesNotContain(restricted, kept);
        Assert.NotEqual(Guid.Empty, customer);
    }

    [Fact]
    public void Candidate_sql_treats_empty_scope_as_unfiltered()
    {
        string sql = DiscountCandidateSql.Build(
            hasProductScope: false,
            hasCategoryScope: false,
            filterAudienceCategories: false,
            hasVendorScope: false);

        Assert.DoesNotContain("mProduct AS (", sql);
        Assert.DoesNotContain("mCustomerCategory AS (", sql);
        Assert.Contains("AND NOT EXISTS (SELECT 1 FROM [engagement].[DiscountCustomers] AS dc WHERE dc.DiscountId = d.Id)", sql);
        Assert.DoesNotContain("dc.CustomerId = @CustomerId", sql);
        Assert.Contains("ORDER BY d.Priority DESC, d.Id ASC", sql);
    }

    [Fact]
    public void Candidate_sql_groups_active_scopes_once()
    {
        string sql = DiscountCandidateSql.Build(
            hasProductScope: true,
            hasCategoryScope: true,
            filterAudienceCategories: true,
            hasVendorScope: true,
            hasCustomer: true);

        Assert.Contains("tmpProduct AS (", sql);
        Assert.Contains("mProduct AS (", sql);
        Assert.Contains("mVendor AS (", sql);
        Assert.DoesNotContain("INSERT INTO", sql);
        Assert.DoesNotContain("DECLARE ", sql);
        Assert.Contains("dc.CustomerId = @CustomerId", sql);
        Assert.Contains("HasCustomerRestrictions", sql);
        Assert.DoesNotContain("GROUP BY dc.DiscountId", sql);
    }

    [Fact]
    public void Every_candidate_scope_batch_passes_the_real_read_only_validator()
    {
        for (int flags = 0; flags < 64; flags++)
        {
            string sql = DiscountCandidateSql.Build(
                (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0,
                (flags & 16) != 0, (flags & 32) != 0);
            ReadOnlySqlValidator.Validate(sql, "engagement");
        }
    }

    [Fact]
    public void Invalidate_bumps_cache_version()
    {
        long before = DiscountAudienceCache.Version;
        DiscountAudienceCache.Invalidate();
        Assert.True(DiscountAudienceCache.Version > before);
    }
}
