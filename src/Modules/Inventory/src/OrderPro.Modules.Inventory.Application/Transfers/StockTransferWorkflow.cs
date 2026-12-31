using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Transfers;

public sealed class StockTransferWorkflow(
    IStockTransferCommandRepository transfers,
    IInventoryLotCommandRepository lots,
    IStockCommandRepository stocks,
    IStockMovementCommandRepository movements,
    IBusinessIdempotency<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
{
    public Task<Result<StockTransferResponse>> TransitionAsync(
        Guid id,
        string rowVersion,
        string idempotencyKey,
        bool dispatch,
        CancellationToken cancellationToken)
    {
        string operationName = dispatch ? InventoryOperations.DispatchTransfer : InventoryOperations.ReceiveTransfer;
        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.TransferTransition(operationName, id, idempotencyKey);
        if (operation.IsFailure)
        {
            return Task.FromResult(Result.Failure<StockTransferResponse>(operation.Error));
        }

        return unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, response => response.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);

        async Task<Result<StockTransferResponse>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
            StockTransfer? doc = await transfers.GetWithLinesAsync(id, ct);
            if (doc is null)
            {
                return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferNotFound(id));
            }

            Result<byte[]> version = RowVersionParser.Parse(rowVersion);
            if (version.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(version.Error);
            }

            transfers.SetOriginalRowVersion(doc, version.Value);
            DateTime now = clock.UtcNow;
            foreach (StockTransferLine line in doc.Lines)
            {
                Guid warehouseId = dispatch ? doc.SourceWarehouseId : doc.DestinationWarehouseId;
                decimal delta = dispatch ? -line.Quantity : line.Quantity;
                Stock? stock = await stocks.GetByProductWarehouseAsync(line.ProductId, warehouseId, ct);
                if (stock is null && dispatch)
                {
                    return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.SourceStockNotFound);
                }

                if (stock is null)
                {
                    Result<Stock> created = Stock.Create(line.ProductId, warehouseId, 0, 0, now);
                    if (created.IsFailure)
                    {
                        return Result.Failure<StockTransferResponse>(created.Error);
                    }

                    stock = created.Value;
                    stocks.Add(stock);
                }

                Result change = stock.ChangeOnHand(delta, now);
                if (change.IsFailure)
                {
                    return Result.Failure<StockTransferResponse>(change.Error);
                }

                Result<StockMovement> movement = StockMovement.Create(
                    stock,
                    line.Quantity,
                    dispatch ? "transfer_out" : "transfer_in",
                    operationName + ":" + id + ":" + line.Id,
                    id,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure<StockTransferResponse>(movement.Error);
                }

                movements.Add(movement.Value);

                if (line.LotId.HasValue)
                {
                    InventoryLot? sourceLot = await lots.GetByIdAsync(line.LotId.Value, ct);
                    if (sourceLot is null)
                    {
                        return Result.Failure<StockTransferResponse>(InventoryLotErrors.NotFound(line.LotId.Value));
                    }

                    if (dispatch)
                    {
                        if (sourceLot.WarehouseId != doc.SourceWarehouseId)
                        {
                            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotWrongWarehouse);
                        }

                        if (sourceLot.ProductId != line.ProductId)
                        {
                            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotProductMismatch);
                        }

                        if (!sourceLot.IsSellable(DateOnly.FromDateTime(now)))
                        {
                            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotNotSellable);
                        }

                        Result dispatched = sourceLot.Dispatch(line.Quantity, now);
                        if (dispatched.IsFailure)
                        {
                            return Result.Failure<StockTransferResponse>(dispatched.Error);
                        }
                    }
                    else
                    {
                        InventoryLot? destinationLot = await lots.GetByIdentityAsync(
                            doc.DestinationWarehouseId, sourceLot.ProductId, sourceLot.LotNumber, ct);
                        if (destinationLot is null)
                        {
                            Result<InventoryLot> createdLot = InventoryLot.Create(
                                sourceLot.ProductId,
                                doc.DestinationWarehouseId,
                                sourceLot.LotNumber,
                                sourceLot.ManufacturedAt,
                                sourceLot.ExpiresAt,
                                0,
                                sourceLot.UnitCost,
                                sourceLot.SupplierReference,
                                now);

                            if (createdLot.IsFailure)
                            {
                                return Result.Failure<StockTransferResponse>(createdLot.Error);
                            }

                            destinationLot = createdLot.Value;
                            lots.Add(destinationLot);
                        }

                        Result received = destinationLot.Receive(line.Quantity, now);
                        if (received.IsFailure)
                        {
                            return Result.Failure<StockTransferResponse>(received.Error);
                        }
                    }
                }
            }

            Result state = dispatch ? doc.Dispatch(now) : doc.Receive(now);
            if (state.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(state.Error);
            }

            scope.SetCompletionTime(now);

            return StockTransferMapping.Map(doc, doc.Lines.Count, false);
        }

        async Task<Result<StockTransferResponse>> ReplayAsync(Guid _, CancellationToken ct)
        {
            StockTransfer? doc = await transfers.GetWithLinesAsync(id, ct);
            return doc is null
                ? Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferNotFound(id))
                : Result.Success(StockTransferMapping.Map(doc, doc.Lines.Count, true));
        }
    }
}
