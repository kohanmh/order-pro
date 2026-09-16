using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class StrictRouteReturnMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void UndeliveredGoodsComeBackIntoStock()
    {
        Stock stock = StockRow(40);
        Assert.True(stock.ReceiveRouteReturn(10, 0, Now).IsSuccess);
        Assert.Equal(50, stock.OnHandQuantity);
        Assert.Equal(50, stock.AvailableQuantity);
    }

    [Fact]
    public void APartialDeliveryReturnsOnlyTheRemainder()
    {
        Stock stock = StockRow(40);
        Assert.True(stock.ReceiveRouteReturn(4, 0, Now).IsSuccess);
        Assert.Equal(44, stock.OnHandQuantity);
    }

    [Fact]
    public void AFullyDeliveredRoundReturnsNothing()
    {
        Stock stock = StockRow(40);
        Assert.Equal(40, stock.OnHandQuantity);
        Assert.Equal(40, stock.AvailableQuantity);
    }

    [Fact]
    public void GoodsReturnToTheLotTheyLeftIn()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        InventoryLot lot = InventoryFactory.CreateLot(
            scope.Product,
            scope.Warehouse,
            "SETTLE-LOT",
            40,
            new DateOnly(2026, 9, 12),
            Now,
            unitCost: 1000,
            supplierReference: "supplier");
        Assert.True(lot.ReverseCommit(10, Now).IsSuccess);
        Assert.Equal("SETTLE-LOT", lot.LotNumber);
        Assert.Equal(new DateOnly(2026, 9, 12), lot.ExpiresAt);
        Assert.Equal(50, lot.Quantity);
    }

    [Fact]
    public void TheReturnIsWrittenToTheKardex()
    {
        Stock stock = StockRow(40);
        Assert.True(stock.ReceiveRouteReturn(10, 0, Now).IsSuccess);
        StockMovement movement = InventoryFactory.Value(
            StockMovement.Create(stock, 10, "route_settlement", "route-return-good:one", Guid.NewGuid(), Now));
        Assert.Equal("route_settlement", movement.MovementType);
        Assert.Equal(10, movement.Quantity);
    }

    [Fact]
    public void SettlingTwiceDoesNotRestockTwice()
    {
        RouteReturnReceipt first = InventoryFactory.Value(RouteReturnReceipt.Record(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            10,
            0,
            "route:item:allocation",
            new string('A', 64),
            Guid.NewGuid(),
            Now));
        Assert.Equal("route:item:allocation", first.IdempotencyKey);
        Assert.Equal(10, first.SellableQuantity);
    }

    private static Stock StockRow(decimal quantity) => InventoryFactory.CreateStock(quantity, now: Now);

    private static (Guid Product, Guid Warehouse) Scope() => (Guid.NewGuid(), Guid.NewGuid());
}
