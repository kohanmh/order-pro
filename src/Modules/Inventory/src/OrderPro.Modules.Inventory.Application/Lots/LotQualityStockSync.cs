using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Lots;

internal static class LotQualityStockSync
{
    public static Result Apply(
        InventoryLot lot,
        InventoryLotStatus from,
        InventoryLotStatus to,
        Stock stock,
        IStockMovementRepository movements,
        string movementType,
        string idempotencyKey,
        Guid correlationId,
        DateTime now)
    {
        decimal delta = InventoryLot.AggregateQuarantineDelta(from, to, lot.Quantity);
        Result quarantine = stock.ChangeQuarantine(delta, now);
        if (quarantine.IsFailure)
        {
            return quarantine;
        }

        if (delta == 0 || lot.Quantity == 0)
        {
            return Result.Success();
        }

        Result<StockMovement> movement = StockMovement.Create(
            stock,
            lot.Quantity,
            movementType,
            idempotencyKey,
            correlationId,
            now);

        if (movement.IsFailure)
        {
            return Result.Failure(movement.Error);
        }

        movements.Insert(movement.Value);
        return Result.Success();
    }
}
