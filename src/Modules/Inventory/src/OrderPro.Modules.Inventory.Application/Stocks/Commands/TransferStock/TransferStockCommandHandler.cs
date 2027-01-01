using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.TransferStock;

internal sealed class TransferStockCommandHandler(
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IWarehouseCommandRepository warehouses,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TransferStockCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        TransferStockCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (request.SourceWarehouseId == request.DestinationWarehouseId)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.InvalidTransfer);
            }

            Warehouse? sourceWarehouse = await warehouses.GetByIdAsync(request.SourceWarehouseId, ct);
            Warehouse? destinationWarehouse = await warehouses.GetByIdAsync(request.DestinationWarehouseId, ct);
            if (sourceWarehouse?.IsDistributorManaged == true || destinationWarehouse?.IsDistributorManaged == true)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.DistributorManagedStock);
            }

            if (!IdempotencyKey.TryNormalizeOptional(request.IdempotencyKey, out string canonical))
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.InvalidIdempotencyKey);
            }
            string outKey = "transfer-out:" + canonical;
            StockMovement? replay = await movements.GetByIdempotencyKeyAsync(outKey, ct);
            if (replay is not null)
            {
                return new InventoryOperationResponse(request.CorrelationId, "transfer", true);
            }

            Stock? source = await stocks.GetByProductWarehouseAsync(
                request.ProductId,
                request.SourceWarehouseId,
                ct);
            Stock? target = await stocks.GetByProductWarehouseAsync(
                request.ProductId,
                request.DestinationWarehouseId,
                ct);

            if (source is null || target is null)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.StockNotFound);
            }

            DateTime now = clock.UtcNow;
            Result sourceChange = source.ChangeOnHand(-request.Quantity, now);
            if (sourceChange.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(sourceChange.Error);
            }

            Result targetChange = target.ChangeOnHand(request.Quantity, now);
            if (targetChange.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(targetChange.Error);
            }

            Result<StockMovement> outbound = StockMovement.Create(
                source,
                request.Quantity,
                "transfer_out",
                outKey,
                request.CorrelationId,
                now);
            Result<StockMovement> inbound = StockMovement.Create(
                target,
                request.Quantity,
                "transfer_in",
                "transfer-in:" + canonical,
                request.CorrelationId,
                now);

            if (outbound.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(outbound.Error);
            }

            if (inbound.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(inbound.Error);
            }

            movements.Add(outbound.Value);
            movements.Add(inbound.Value);
            return new InventoryOperationResponse(request.CorrelationId, "transfer", false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
