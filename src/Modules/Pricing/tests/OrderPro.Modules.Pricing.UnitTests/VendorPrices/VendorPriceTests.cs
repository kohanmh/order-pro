
using OrderPro.Modules.Pricing.Domain.VendorPrices;
namespace OrderPro.Modules.Pricing.UnitTests.VendorPrices;

public sealed class VendorPriceTests
{
    [Fact]
    public void Store_price_requires_customer()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        Assert.True(VendorPrice.Create(
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            1,
            10m,
            5m,
            now,
            now.AddDays(1),
            now).IsFailure);
    }

    [Fact]
    public void Rejects_negative_money_invalid_window_and_low_quantity()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var productId = Guid.NewGuid();

        Assert.True(VendorPrice.Create(productId, null, null, 0, 10m, 1m, now, now.AddDays(1), now).IsFailure);
        Assert.True(VendorPrice.Create(productId, null, null, 1, -1m, 1m, now, now.AddDays(1), now).IsFailure);
        Assert.True(VendorPrice.Create(productId, null, null, 1, 10m, -1m, now, now.AddDays(1), now).IsFailure);
        Assert.True(VendorPrice.Create(productId, null, null, 1, 10m, 1m, now, now, now).IsFailure);
        Assert.True(VendorPrice.Create(productId, Guid.NewGuid(), Guid.NewGuid(), 1, 10.125m, 1.125m, now, now.AddDays(1), now).IsSuccess);
    }

    [Fact]
    public void Configure_persists_scope_and_created_by_on_create()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var offerId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        VendorPrice price = VendorPrice.Create(
            offerId,
            null,
            null,
            1,
            10m,
            5m,
            now,
            now.AddDays(1),
            now,
            actorId).Value;

        Assert.Equal(actorId, price.CreatedByUserId);
        Assert.Equal("global", price.ScopeKind);

        Assert.True(price.Configure(offerId, customerId, storeId, 2, 12m, 6m, now, now.AddDays(2), true).IsSuccess);
        Assert.Equal(customerId, price.CustomerId);
        Assert.Equal(storeId, price.StoreId);
        Assert.Equal(2, price.MinimumQuantity);
        Assert.Equal("store", price.ScopeKind);
    }
}
