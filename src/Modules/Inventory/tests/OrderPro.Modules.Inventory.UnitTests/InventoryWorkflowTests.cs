using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;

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
        CycleCountLine line = InventoryFactory.Value(CycleCountLine.Create(Guid.NewGuid(), Guid.NewGuid(), 8));
        Assert.True(line.Post(10, "damage").IsSuccess);
        Assert.Equal(-2, line.VarianceQuantity);
        Assert.True(line.Post(10, "again").IsFailure);
    }
}
