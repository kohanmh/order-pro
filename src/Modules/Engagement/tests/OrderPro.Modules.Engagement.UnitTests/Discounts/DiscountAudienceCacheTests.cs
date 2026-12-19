using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

[Collection(DiscountAudienceCacheCollection.Name)]
public sealed class DiscountAudienceCacheTests
{
    [Fact]
    public void Customer_cache_does_not_leak_across_customers()
    {
        DiscountAudienceCache.Invalidate();
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();
        var discountA = Guid.NewGuid();
        var discountB = Guid.NewGuid();

        DiscountAudienceCache.StoreCustomer(customerA, DiscountAudienceCache.Version, [discountA]);
        DiscountAudienceCache.StoreCustomer(customerB, DiscountAudienceCache.Version, [discountB]);

        Assert.True(DiscountAudienceCache.TryReadCustomer(customerA, out HashSet<Guid> matchedA));
        Assert.True(DiscountAudienceCache.TryReadCustomer(customerB, out HashSet<Guid> matchedB));
        Assert.Equal([discountA], matchedA);
        Assert.Equal([discountB], matchedB);
        Assert.DoesNotContain(discountB, matchedA);
        Assert.DoesNotContain(discountA, matchedB);
    }

    [Fact]
    public void Invalidate_drops_previous_customer_and_restricted_entries()
    {
        var customerId = Guid.NewGuid();
        var discountId = Guid.NewGuid();
        DiscountAudienceCache.StoreRestricted(DiscountAudienceCache.Version, [discountId]);
        DiscountAudienceCache.StoreCustomer(customerId, DiscountAudienceCache.Version, [discountId]);

        DiscountAudienceCache.Invalidate();

        Assert.False(DiscountAudienceCache.TryReadRestricted(out _));
        Assert.False(DiscountAudienceCache.TryReadCustomer(customerId, out _));
    }

    [Fact]
    public void Stale_version_is_not_stored_after_invalidation()
    {
        long loadedVersion = DiscountAudienceCache.Version;
        DiscountAudienceCache.Invalidate();
        DiscountAudienceCache.StoreCustomer(Guid.NewGuid(), loadedVersion, [Guid.NewGuid()]);
        DiscountAudienceCache.StoreRestricted(loadedVersion, [Guid.NewGuid()]);

        Assert.Equal(0, DiscountAudienceCache.CustomerEntryCount);
        Assert.False(DiscountAudienceCache.TryReadRestricted(out _));
    }

    [Fact]
    public void Cached_sets_are_copied_so_callers_cannot_mutate_entries()
    {
        DiscountAudienceCache.Invalidate();
        var customerId = Guid.NewGuid();
        var discountId = Guid.NewGuid();
        HashSet<Guid> source = [discountId];
        DiscountAudienceCache.StoreCustomer(customerId, DiscountAudienceCache.Version, source);
        source.Add(Guid.NewGuid());

        Assert.True(DiscountAudienceCache.TryReadCustomer(customerId, out HashSet<Guid> cached));
        cached.Clear();
        Assert.True(DiscountAudienceCache.TryReadCustomer(customerId, out HashSet<Guid> again));
        Assert.Equal([discountId], again);
    }
}
