
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
namespace OrderPro.Modules.Pricing.UnitTests.VendorPrices;

public sealed class VendorPriceHistoryTests
{
    [Fact]
    public void Capture_records_price_scope_and_audit_actor()
    {
        var now = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        DateTime changedAt = now.AddMinutes(5);
        var vendorProductId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        VendorPrice price = VendorPrice.Create(
            vendorProductId,
            customerId,
            storeId,
            2,
            125.456m,
            90.123m,
            now,
            now.AddDays(1),
            now,
            actorId).Value;

        var history = VendorPriceHistory.Capture(price, "price-update", changedAt, actorId);

        Assert.Equal(price.Id, history.VendorPriceId);
        Assert.Equal(vendorProductId, history.VendorProductId);
        Assert.Equal(customerId, history.CustomerId);
        Assert.Equal(storeId, history.StoreId);
        Assert.Equal(125.46m, history.Price);
        Assert.Equal(90.12m, history.UnitCost);
        Assert.Equal("price-update", history.ChangeKind);
        Assert.Equal(actorId, history.ChangedByUserId);
        Assert.Equal(changedAt, history.ChangedAtUtc);
    }

    [Fact]
    public void Capture_trims_change_kind_and_does_not_persist_empty_actor()
    {
        var now = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        VendorPrice price = VendorPrice.Create(Guid.NewGuid(), null, null, 1, 10m, 5m, now, null, now).Value;

        var history = VendorPriceHistory.Capture(price, "  create  ", now, Guid.Empty);

        Assert.Equal("create", history.ChangeKind);
        Assert.Null(history.ChangedByUserId);
        Assert.Equal("global", price.ScopeKind);
    }
}
