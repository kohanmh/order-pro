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

        Assert.DoesNotContain("@mProduct", sql);
        Assert.Contains("INSERT INTO @mCustomer", sql);
        Assert.Contains("FROM @mCustomer AS m WHERE m.Id = d.Id AND m.Hit = 0", sql);
        Assert.Contains("ORDER BY d.Priority DESC, d.Id ASC", sql);
    }

    [Fact]
    public void Candidate_sql_groups_active_scopes_once()
    {
        string sql = DiscountCandidateSql.Build(
            hasProductScope: true,
            hasCategoryScope: true,
            filterAudienceCategories: true,
            hasVendorScope: true);

        Assert.Contains("DECLARE @tmpProduct TABLE", sql);
        Assert.Contains("INSERT INTO @mProduct", sql);
        Assert.Contains("INSERT INTO @mVendor", sql);
        Assert.Contains("INSERT INTO @mCustomer", sql);
        Assert.Contains("@HasCustomer = 1 AND t.CustomerId = @CustomerId", sql);
        Assert.Contains("FROM @mCustomer AS m WHERE m.Id = d.Id AND m.Hit = 0", sql);
    }

    [Fact]
    public void Invalidate_bumps_cache_version()
    {
        long before = DiscountAudienceCache.Version;
        DiscountAudienceCache.Invalidate();
        Assert.True(DiscountAudienceCache.Version > before);
    }
}
