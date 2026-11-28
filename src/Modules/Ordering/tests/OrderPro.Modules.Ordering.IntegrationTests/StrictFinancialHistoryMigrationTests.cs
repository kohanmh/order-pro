using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictFinancialHistoryMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void OrderItemIsImmutable()
    {
        System.Reflection.PropertyInfo[] properties = typeof(OrderLine).GetProperties()
            .Where(x => x.Name is nameof(OrderLine.Quantity) or nameof(OrderLine.UnitPriceMinorUnits))
            .ToArray();
        Assert.All(properties, x => Assert.True(x.SetMethod is null || !x.SetMethod.IsPublic));
    }

    [Fact]
    public void ProductAndCustomerDeletionAreProtectedBySnapshots()
    {
        Order record = Record();
        OrderLine line = Assert.Single(record.Lines);
        Assert.NotEqual(Guid.Empty, record.CustomerId);
        Assert.NotEqual(Guid.Empty, line.ProductId);
        Assert.Equal("Product", line.ProductNameSnapshot);
        Assert.Equal("Customer", record.CustomerNameSnapshot);
    }

    [Fact]
    public void StoreAndVendorBranchProvenanceAreProtected()
    {
        Order record = Record();
        OrderLine line = Assert.Single(record.Lines);
        Assert.NotNull(record.StoreId);
        Assert.NotNull(line.VendorBranchId);
        Assert.Equal("Vendor", line.VendorNameSnapshot);
        Assert.Equal("Store", record.StoreNameSnapshot);
    }

    [Fact]
    public void StatusChangesRequireAuditedTransitionService()
    {
        Assert.True(OrderLifecycle.EnsureTransition(OrderStatus.Pending, OrderStatus.Delivered).IsFailure);
        Assert.True(OrderLifecycle.EnsureTransition(OrderStatus.Pending, OrderStatus.Approved).IsSuccess);
    }

    [Fact]
    public void OrderTotalFormulaIsValidated()
    {
        VendorOrder vendor = VendorOrder.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            100,
            "",
            Now).Value;
        Assert.True(vendor.SetFinancialSnapshot(101, 0).IsFailure);
        Assert.True(vendor.SetFinancialSnapshot(10, 5).IsSuccess);
        Assert.Equal(95, vendor.TotalMinorUnits);
    }

    [Fact]
    public void AdminInvalidTransitionIsReportedWithoutMutation()
    {
        Order order = Record();
        Assert.True(order.Submit().IsSuccess);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Result failed = order.Transition(OrderStatus.Delivered);
        Assert.True(failed.IsFailure);
        Assert.Equal(OrderErrors.InvalidTransition, failed.Error);
        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    private static Order Record()
    {
        Order order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now, Guid.NewGuid()).Value;
        order.CaptureCheckoutSnapshot(
            "address",
            "recipient",
            "09120000000",
            "Customer",
            "Store",
            "Vendor",
            "",
            "",
            "",
            "",
            "");
        Assert.True(order.AddQuotedLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1),
            Guid.NewGuid(),
            70,
            "vendor_price",
            "vendor-price:test",
            "Product",
            "SKU",
            "case",
            "Vendor",
            0,
            0,
            0).IsSuccess);
        return order;
    }
}
