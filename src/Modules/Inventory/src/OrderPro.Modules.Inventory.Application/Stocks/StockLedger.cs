using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks;

internal static class StockLedger
{
    public static Task<Result<InventoryOperationResponse>> ChangeAsync(
        IStockCommandRepository stocks,
        IStockMovementCommandRepository movements,
        IWarehouseCommandRepository warehouses,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        Guid productId,
        Guid warehouseId,
        decimal quantity,
        string idempotencyKey,
        Guid correlationId,
        string rowVersion,
        string type,
        decimal delta,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (quantity == 0)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.InvalidOperation);
            }

            if (!IdempotencyKey.TryNormalizeOptional(idempotencyKey, out string canonical))
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.InvalidIdempotencyKey);
            }
            string key = type + ":" + canonical;
            Warehouse? warehouse = await warehouses.GetByIdAsync(warehouseId, ct);
            if (warehouse?.IsDistributorManaged == true)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.DistributorManagedStock);
            }

            Stock? stock = await stocks.GetByProductWarehouseAsync(productId, warehouseId, ct);
            if (stock is null)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.StockNotFound);
            }

            StockMovement? prior = await movements.GetByIdempotencyKeyAsync(key, ct);
            if (prior is not null)
            {
                if (prior.StockId != stock.Id
                    || prior.Quantity != Math.Abs(delta)
                    || prior.CorrelationId != correlationId)
                {
                    return Result.Failure<InventoryOperationResponse>(InventoryErrors.IdempotencyConflict);
                }

                return new InventoryOperationResponse(stock.Id, type, true);
            }

            Result<byte[]> version = RowVersionParser.Parse(rowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(version.Error);
            }

            stocks.SetOriginalRowVersion(stock, version.Value);
            DateTime now = clock.UtcNow;
            Result change = stock.ChangeOnHand(delta, now);
            if (change.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(change.Error);
            }

            Result<StockMovement> movement = StockMovement.Create(
                stock,
                delta,
                type,
                key,
                correlationId,
                now);

            if (movement.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(movement.Error);
            }

            movements.Add(movement.Value);
            return new InventoryOperationResponse(stock.Id, type, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
