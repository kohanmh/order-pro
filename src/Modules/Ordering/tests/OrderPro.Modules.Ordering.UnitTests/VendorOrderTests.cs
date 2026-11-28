using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class VendorOrderTests
{
    [Fact]
    public void VendorOrderFollowsSupplierFulfillmentLifecycle()
    {
        DateTime now = DateTime.UtcNow;
        VendorOrder vendorOrder = CreateVendorOrder(100, now);

        Assert.True(vendorOrder.Transition("approve", now).IsSuccess);
        Assert.True(vendorOrder.Transition("process", now).IsSuccess);
        Assert.True(vendorOrder.Transition("ship", now).IsSuccess);
        Assert.True(vendorOrder.Transition("deliver", now).IsSuccess);
        Assert.Equal(VendorOrderStatus.Delivered, vendorOrder.Status);
    }

    [Fact]
    public void DeliveredVendorOrderCannotBeCancelled()
    {
        DateTime now = DateTime.UtcNow;
        VendorOrder vendorOrder = CreateVendorOrder(100, now);
        Assert.True(vendorOrder.Transition("approve", now).IsSuccess);
        Assert.True(vendorOrder.Transition("process", now).IsSuccess);
        Assert.True(vendorOrder.Transition("ship", now).IsSuccess);
        Assert.True(vendorOrder.Transition("deliver", now).IsSuccess);

        Result result = vendorOrder.Transition("cancel", now);

        Assert.True(result.IsFailure);
        Assert.Equal(VendorOrderErrors.InvalidTransition.Code, result.Error.Code);
    }

    [Fact]
    public void VendorFinancialSnapshotIncludesDiscountAndTax()
    {
        VendorOrder vendorOrder = CreateVendorOrder(1_000, DateTime.UtcNow);

        Assert.True(vendorOrder.SetFinancialSnapshot(150, 77).IsSuccess);
        Assert.Equal(150, vendorOrder.DiscountMinorUnits);
        Assert.Equal(77, vendorOrder.TaxMinorUnits);
        Assert.Equal(927, vendorOrder.TotalMinorUnits);
    }

    [Fact]
    public void VendorFinancialSnapshotRejectsDiscountAboveSubtotal()
    {
        VendorOrder vendorOrder = CreateVendorOrder(100, DateTime.UtcNow);

        Result result = vendorOrder.SetFinancialSnapshot(101, 0);

        Assert.True(result.IsFailure);
        Assert.Equal(VendorOrderErrors.InvalidTotals.Code, result.Error.Code);
    }

    private static VendorOrder CreateVendorOrder(long subtotal, DateTime now) =>
        OrderingFactory.Value(VendorOrder.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            subtotal,
            "",
            now));
}
