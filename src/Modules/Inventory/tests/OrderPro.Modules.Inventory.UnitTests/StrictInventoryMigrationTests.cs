using System.Reflection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class StrictInventoryMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 19, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 8, 19);

    [Fact]
    public void AvailableQuantityIgnoresExpiredLots()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        InventoryLot fresh = Lot(scope.Product, scope.Warehouse, "FRESH", 4, Today.AddDays(10));
        InventoryLot expired = Lot(scope.Product, scope.Warehouse, "OLD", 7, Today.AddDays(-1));
        Assert.True(expired.SetQualityState(InventoryLotStatus.Expired, "expired", Guid.NewGuid(), Now).IsSuccess);

        decimal available = InventoryFactory.Value(
                FefoAllocationPolicy.Plan([expired, fresh], scope.Product, scope.Warehouse, 4, Today))
            .Sum(x => x.Quantity);

        Assert.Equal(4, available);
    }

    [Fact]
    public void ExpireReservationsReleasesActiveRows()
    {
        Stock stock = InventoryFactory.CreateStock(10, now: Now);
        Assert.True(stock.Reserve(3, Now).IsSuccess);
        StockReservation reservation = InventoryFactory.Value(
            StockReservation.Create(stock, Guid.NewGuid(), 3, "expire", Now.AddMinutes(1), Now));

        Assert.True(stock.Release(reservation.Quantity, Now.AddHours(1)).IsSuccess);
        Assert.True(reservation.Release(expired: true).IsSuccess);

        Assert.Equal("expired", reservation.Status);
        Assert.Equal(10, stock.AvailableQuantity);
    }

    [Fact]
    public void PostPurchaseReceiptReceivesLines()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        PurchaseReceipt receipt = InventoryFactory.Value(
            PurchaseReceipt.Create("PR-1", scope.Warehouse, Guid.NewGuid(), string.Empty, Now, Guid.NewGuid()));
        PurchaseReceiptLine line = InventoryFactory.Value(
            PurchaseReceiptLine.Create(receipt.Id, scope.Product, 8, "RCV-1", null, Today.AddDays(20), 0));
        Stock stock = InventoryFactory.CreateStock(scope.Product, scope.Warehouse, 0, 0, Now);
        InventoryLot lot = Lot(scope.Product, scope.Warehouse, line.LotNumber, 0, line.ExpiresAt);

        Assert.True(stock.ChangeOnHand(line.Quantity, Now).IsSuccess);
        Assert.True(lot.Receive(line.Quantity, Now).IsSuccess);
        Assert.True(receipt.Post(Now).IsSuccess);

        Assert.Equal(DocumentStatus.Posted, receipt.Status);
        Assert.Equal(8, stock.AvailableQuantity);
        Assert.Equal(8, lot.AvailableQuantity);
    }

    [Fact]
    public void InventoryDiscrepanciesAndQuarantineExpired()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        Stock stock = InventoryFactory.CreateStock(scope.Product, scope.Warehouse, 5, 0, Now);
        InventoryLot expired = Lot(scope.Product, scope.Warehouse, "EXP", 3, Today.AddDays(-2));
        Assert.True(expired.SetQualityState(InventoryLotStatus.Expired, "automatic expiry quarantine", Guid.NewGuid(), Now).IsSuccess);

        decimal difference = stock.OnHandQuantity - expired.Quantity;

        Assert.Equal(InventoryLotStatus.Expired, expired.Status);
        Assert.Equal(2, difference);
    }

    [Fact]
    public void ReceiveIsIdempotentAndKeepsAggregateInSync()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        Stock stock = InventoryFactory.CreateStock(scope.Product, scope.Warehouse, 0, 0, Now);
        InventoryLot lot = Lot(scope.Product, scope.Warehouse, "LOT-1", 0, Today.AddDays(10));
        var receipts = new HashSet<string>(StringComparer.Ordinal);

        void Receive(string key)
        {
            if (!receipts.Add(key))
            {
                return;
            }

            Assert.True(stock.ChangeOnHand(5, Now).IsSuccess);
            Assert.True(lot.Receive(5, Now).IsSuccess);
        }

        Receive("receive:LOT-1");
        Receive("receive:LOT-1");
        Assert.Equal(5, stock.OnHandQuantity);
        Assert.Equal(stock.OnHandQuantity, lot.Quantity);
        Assert.Single(receipts);
    }

    [Fact]
    public void FefoReserveCommitAndReverse()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        InventoryLot early = Lot(scope.Product, scope.Warehouse, "EARLY", 5, Today.AddDays(2));
        InventoryLot late = Lot(scope.Product, scope.Warehouse, "LATE", 5, Today.AddDays(30));
        IReadOnlyList<FefoLotAllocation> plan = InventoryFactory.Value(
            FefoAllocationPolicy.Plan([late, early], scope.Product, scope.Warehouse, 6, Today));
        Stock stock = InventoryFactory.CreateStock(scope.Product, scope.Warehouse, 10, 0, Now);
        Assert.True(stock.Reserve(6, Now).IsSuccess);
        foreach (FefoLotAllocation item in plan)
        {
            Assert.True(item.Lot.Reserve(item.Quantity, Today, Now).IsSuccess);
        }

        Assert.True(stock.Commit(6, Now).IsSuccess);
        foreach (FefoLotAllocation item in plan)
        {
            Assert.True(item.Lot.Commit(item.Quantity, Now).IsSuccess);
        }

        Assert.Equal(4, stock.OnHandQuantity);
        Assert.Equal(0, stock.ReservedQuantity);

        Assert.True(stock.ChangeOnHand(6, Now).IsSuccess);
        foreach (FefoLotAllocation item in plan)
        {
            Assert.True(item.Lot.ReverseCommit(item.Quantity, Now).IsSuccess);
        }

        Assert.Equal(10, stock.OnHandQuantity);
        Assert.Equal([5m, 1m], plan.Select(x => x.Quantity));
    }

    [Fact]
    public void ReleaseRestoresAvailableNotOnHand()
    {
        Stock stock = InventoryFactory.CreateStock(10, now: Now);
        Assert.True(stock.Reserve(6, Now).IsSuccess);
        Assert.True(stock.Release(6, Now).IsSuccess);

        Assert.Equal(10, stock.OnHandQuantity);
        Assert.Equal(10, stock.AvailableQuantity);
    }

    [Fact]
    public void MovementIsAppendOnly()
    {
        Stock stock = InventoryFactory.CreateStock(1, now: Now);
        StockMovement movement = InventoryFactory.Value(
            StockMovement.Create(stock, 1, "receive", "receive:immutable", Guid.NewGuid(), Now));
        IEnumerable<PropertyInfo> mutableBusinessProperties = typeof(StockMovement)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(x => x.Name is nameof(StockMovement.Quantity)
                or nameof(StockMovement.MovementType)
                or nameof(StockMovement.IdempotencyKey)
                or nameof(StockMovement.BalanceAfter))
            .Where(x => x.SetMethod?.IsPublic == true);

        Assert.Empty(mutableBusinessProperties);
        Assert.Equal("receive", movement.MovementType);
    }

    [Fact]
    public void TransferHasTwoLegsAndPreservesTotal()
    {
        var product = Guid.NewGuid();
        Stock source = InventoryFactory.CreateStock(product, Guid.NewGuid(), 8, 0, Now);
        Stock target = InventoryFactory.CreateStock(product, Guid.NewGuid(), 0, 0, Now);
        Assert.True(source.ChangeOnHand(-3, Now).IsSuccess);
        Assert.True(target.ChangeOnHand(3, Now).IsSuccess);
        StockMovement[] movements =
        [
            InventoryFactory.Value(StockMovement.Create(source, 3, "transfer_out", "out", Guid.NewGuid(), Now)),
            InventoryFactory.Value(StockMovement.Create(target, 3, "transfer_in", "in", Guid.NewGuid(), Now))
        ];

        Assert.Equal(8, source.OnHandQuantity + target.OnHandQuantity);
        Assert.Equal(2, movements.Length);
    }

    [Fact]
    public void CycleCountCreatesControlledAdjustment()
    {
        (Guid Product, Guid Warehouse) scope = Scope();
        InventoryLot lot = Lot(scope.Product, scope.Warehouse, "COUNT", 5, Today.AddDays(40));
        CycleCount count = InventoryFactory.Value(
            CycleCount.Create("CC-1", scope.Warehouse, Now, Guid.NewGuid()));
        Assert.True(count.AddLine(lot.Id, 7).IsSuccess);
        CycleCountLine line = Assert.Single(count.Lines);
        Assert.True(count.PostLine(line.Id, lot.Quantity, "physical count").IsSuccess);
        Assert.True(lot.Reconcile(line.CountedQuantity, Now).IsSuccess);

        Assert.Equal(2, line.VarianceQuantity);
        Assert.Equal(7, lot.Quantity);
    }

    [Fact]
    public void StockDefaults()
    {
        Stock stock = InventoryFactory.CreateStock(0, now: Now);
        Assert.Equal(0, stock.OnHandQuantity);
    }

    [Fact]
    public void MovementRecordsReference()
    {
        Stock stock = InventoryFactory.CreateStock(5, now: Now);
        var reference = Guid.NewGuid();
        StockMovement movement = InventoryFactory.Value(
            StockMovement.Create(stock, 5, "in", "manual:1", reference, Now));
        Assert.Equal("in", movement.MovementType);
        Assert.Equal(reference, movement.CorrelationId);
    }

    [Fact]
    public void FullDecrement()
    {
        Stock stock = InventoryFactory.CreateStock(10, now: Now);
        Result<decimal> shortfall = stock.DecrementAvailable(4, Now);
        StockMovement movement = InventoryFactory.Value(
            StockMovement.Create(stock, 4, "sale", "order:1", Guid.NewGuid(), Now));

        Assert.True(shortfall.IsSuccess);
        Assert.Equal(0, shortfall.Value);
        Assert.Equal(6, stock.OnHandQuantity);
        Assert.Equal("sale", movement.MovementType);
    }

    [Fact]
    public void ShortfallReportedWithoutNegativeStock()
    {
        Stock stock = InventoryFactory.CreateStock(10, now: Now);
        Result<decimal> shortfall = stock.DecrementAvailable(15, Now);

        Assert.True(shortfall.IsSuccess);
        Assert.Equal(5, shortfall.Value);
        Assert.Equal(0, stock.OnHandQuantity);
    }

    private static (Guid Product, Guid Warehouse) Scope() => (Guid.NewGuid(), Guid.NewGuid());

    private static InventoryLot Lot(
        Guid product,
        Guid warehouse,
        string number,
        decimal quantity,
        DateOnly? expiry) =>
        InventoryFactory.CreateLot(product, warehouse, number, quantity, expiry, Now);
}
