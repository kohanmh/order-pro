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
}
