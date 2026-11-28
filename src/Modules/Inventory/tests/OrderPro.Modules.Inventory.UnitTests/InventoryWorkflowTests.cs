using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class InventoryWorkflowTests
{
    [Fact]
    public void LotUsesHalfOpenQualityRulesAndFefoSellability()
    {
        DateTime now = DateTime.UtcNow;
        var today = new DateOnly(2026, 8, 19);
        InventoryLot lot = InventoryFactory.CreateLot(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "LOT-1",
            10,
            today,
            now,
            manufacturedAt: today.AddDays(-10),
            unitCost: 4,
            supplierReference: "supplier");

        Assert.True(lot.IsSellable(today));
        Assert.True(lot.SetQualityState(InventoryLotStatus.Quarantine, "inspection", Guid.NewGuid(), now).IsSuccess);
        Assert.False(lot.IsSellable(today));
        Assert.True(lot.SetQualityState(InventoryLotStatus.Quarantine, "inspection", Guid.NewGuid(), now).IsSuccess);
        Assert.Equal(10, InventoryLot.AggregateQuarantineDelta(InventoryLotStatus.Active, InventoryLotStatus.Quarantine, 10));
        Assert.Equal(-10, InventoryLot.AggregateQuarantineDelta(InventoryLotStatus.Quarantine, InventoryLotStatus.Active, 10));
        Assert.Equal(0, InventoryLot.AggregateQuarantineDelta(InventoryLotStatus.Quarantine, InventoryLotStatus.Expired, 10));
    }

    [Fact]
    public void LotIdentityAndAllocationCannotBeBrokenByCount()
    {
        InventoryLot lot = InventoryFactory.CreateLot(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "LOT-2",
            10,
            null,
            DateTime.UtcNow,
            supplierReference: string.Empty);

        Result<decimal> variance = lot.Reconcile(7, DateTime.UtcNow);
        Assert.True(variance.IsSuccess);
        Assert.Equal(-3, variance.Value);
        Assert.Equal(7, lot.Quantity);
    }

    [Fact]
    public void PurchaseReceiptIsImmutableAfterPosting()
    {
        DateTime now = DateTime.UtcNow;
        PurchaseReceipt receipt = InventoryFactory.Value(
            PurchaseReceipt.Create("PR-1", Guid.NewGuid(), Guid.NewGuid(), string.Empty, now, Guid.NewGuid()));
        Assert.True(receipt.Post(now).IsSuccess);
        Assert.True(receipt.Post(now).IsSuccess);
        Assert.Equal(DocumentStatus.Posted, receipt.Status);
        Assert.True(receipt.Cancel().IsFailure);
    }

    [Fact]
    public void TransferEnforcesDispatchBeforeReceive()
    {
        DateTime now = DateTime.UtcNow;
        StockTransfer transfer = InventoryFactory.Value(
            StockTransfer.Create("TR-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now));
        Assert.True(transfer.Receive(now).IsFailure);
        Assert.True(transfer.Dispatch(now).IsSuccess);
        Assert.True(transfer.Receive(now).IsSuccess);
        Assert.Equal(TransferStatus.Received, transfer.Status);
    }

    [Fact]
    public void CycleCountLineCapturesImmutableVariance()
    {
        CycleCount count = InventoryFactory.Value(
            CycleCount.Create("CC-1", Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid()));
        Assert.True(count.AddLine(Guid.NewGuid(), 8, "damage").IsSuccess);
        CycleCountLine line = Assert.Single(count.Lines);
        Assert.True(count.PostLine(line.Id, 10, string.Empty).IsSuccess);
        Assert.Equal(-2, line.VarianceQuantity);
        Assert.Equal("damage", line.Reason);
        Assert.True(count.PostLine(line.Id, 10, "again").IsFailure);
    }

    [Fact]
    public void WarehouseLocksVendorBranchAfterOccupancy()
    {
        Warehouse warehouse = InventoryFactory.Value(Warehouse.Create("Main", "WH-1", Guid.NewGuid()));
        Guid original = warehouse.VendorBranchId!.Value;
        Assert.True(warehouse.Update("Main", "WH-1", Guid.NewGuid(), true, occupancyLock: true).IsFailure);
        Assert.Equal(original, warehouse.VendorBranchId);
        Assert.True(warehouse.Update("Main west", "WH-1", null, true, occupancyLock: true).IsSuccess);
        Assert.Equal(original, warehouse.VendorBranchId);
        Assert.True(warehouse.Update("Main east", "WH-1", original, true, occupancyLock: true).IsSuccess);
    }
}
