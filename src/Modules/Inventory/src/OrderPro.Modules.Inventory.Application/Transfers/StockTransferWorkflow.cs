using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Transfers;

public sealed class StockTransferWorkflow(
    IStockTransferRepository transfers,
    IInventoryLotRepository lots,
    IStockRepository stocks,
    IStockMovementRepository movements,
    IInventoryOperationRepository operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
{
    public Task<Result<StockTransferResponse>> TransitionAsync(
        Guid id,
        string rowVersion,
        string idempotencyKey,
        bool dispatch,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            string operation = dispatch ? "dispatch_transfer" : "receive_transfer";
            string fingerprint = IdempotencyFingerprint.Compute(id);
            IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
                operations, operation, idempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<StockTransferResponse>(replay.Error);
            }

            StockTransfer? doc = await transfers.GetWithLinesAsync(id, ct);
            if (doc is null)
            {
                return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferNotFound(id));
            }

            if (replay.ShouldReplay)
            {
                return StockTransferMapping.Map(doc, doc.Lines.Count, true);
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
                    stocks.Insert(stock);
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
                    operation + ":" + id + ":" + line.Id,
                    id,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure<StockTransferResponse>(movement.Error);
                }

                movements.Insert(movement.Value);

                if (line.LotId.HasValue)
                {
                    InventoryLot? sourceLot = await lots.GetAsync(line.LotId.Value, ct);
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
                            lots.Insert(destinationLot);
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

            Result<InventoryOperation> claim = InventoryOperation.Create(
                operation, idempotencyKey, fingerprint, id, now);
            if (claim.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(claim.Error);
            }

            operations.Insert(claim.Value);
            return StockTransferMapping.Map(doc, doc.Lines.Count, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
