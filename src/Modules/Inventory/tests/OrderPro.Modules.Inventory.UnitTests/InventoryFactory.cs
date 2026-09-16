using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

internal static class InventoryFactory
{
    public static T Value<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    public static Stock CreateStock(decimal onHand, decimal quarantined = 0, DateTime? now = null) =>
        Value(Stock.Create(Guid.NewGuid(), Guid.NewGuid(), onHand, quarantined, now ?? DateTime.UtcNow));

    public static Stock CreateStock(
        Guid productId,
        Guid warehouseId,
        decimal onHand,
        decimal quarantined,
        DateTime now) =>
        Value(Stock.Create(productId, warehouseId, onHand, quarantined, now));

    public static InventoryLot CreateLot(
        Guid productId,
        Guid warehouseId,
        string number,
        decimal quantity,
        DateOnly? expiry,
        DateTime now,
        DateOnly? manufacturedAt = null,
        decimal unitCost = 0,
        string supplierReference = "test") =>
        Value(InventoryLot.Create(
            productId,
            warehouseId,
            number,
            manufacturedAt,
            expiry,
            quantity,
            unitCost,
            supplierReference,
            now));
}
