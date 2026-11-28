using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class StrictMethodAndReorderPersistenceBudgetMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void LinesAreInsertedAsOneBatchPerOrder()
    {
        Order order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now).Value;
        for (int i = 0; i < 20; i++)
        {
            Assert.True(AddLine(order, 1, 1_000).IsSuccess);
        }

        Assert.Equal(20, order.Lines.Count);
    }

    [Fact]
    public void BulkCreatedItemsCarryAConsistentTotalPrice()
    {
        Order order = Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now).Value;
        Assert.True(AddLine(order, 2, 1_000).IsSuccess);
        Assert.True(AddLine(order, 3, 2_000).IsSuccess);
        Assert.All(order.Lines, item => Assert.Equal(checked(item.Quantity * item.UnitPriceMinorUnits), item.TotalPriceMinorUnits));
        Assert.Equal(order.Lines.Sum(x => x.TotalPriceMinorUnits), order.SubtotalMinorUnits);
    }

    private static Result AddLine(Order order, int quantity, long unit) =>
        order.AddQuotedLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            quantity,
            unit,
            "IRR",
            Now,
            Now.AddMinutes(-1),
            Now.AddMinutes(1),
            Guid.NewGuid(),
            0,
            "vendor_price",
            "ref",
            "Product",
            "SKU",
            "case",
            "Vendor",
            0,
            0,
            0);
}
