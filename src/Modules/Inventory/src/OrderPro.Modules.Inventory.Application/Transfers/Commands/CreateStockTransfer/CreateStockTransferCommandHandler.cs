using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;

internal sealed class CreateStockTransferCommandHandler(
    IWarehouseCommandRepository warehouses,
    IInventoryLotCommandRepository lots,
    IStockTransferCommandRepository transfers,
    IBusinessIdempotencyStore<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateStockTransferCommand, StockTransferResponse>
{
    public async Task<Result<StockTransferResponse>> Handle(
        CreateStockTransferCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 500)
        {
            return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.InvalidLineCount);
        }

        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.TransferNumber, request.SourceWarehouseId, request.DestinationWarehouseId,
                request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotId)
                    .Select(x => new object?[] { x.ProductId, x.LotId, x.Quantity }).ToArray()],
            ["v1", request.TransferNumber, request.SourceWarehouseId, request.DestinationWarehouseId,
                string.Join(';', request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotId)
                    .Select(x => $"{x.ProductId:N}:{x.LotId:N}:{x.Quantity}"))]);

        bool replayed = false;
        Result<StockTransfer> result = await unitOfWork.ExecuteSerializableAsync<StockTransfer>(async ct =>
        {
            IdempotencyDecision replay = await InventoryOperationGuard.ReserveAsync(
                operations, "create_transfer", request.IdempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<StockTransfer>(replay.Error);
            }

            if (replay.ShouldReplay)
            {
                replayed = true;
                StockTransfer? existing = await transfers.GetWithLinesAsync(replay.ResourceId, ct);
                return existing is null ? Result.Failure<StockTransfer>(InventoryDocumentErrors.TransferNotFound(replay.ResourceId)) : Result.Success(existing);
            }

            if (!await warehouses.IsActiveAsync(request.SourceWarehouseId, ct)
                || !await warehouses.IsActiveAsync(request.DestinationWarehouseId, ct))
            {
                return Result.Failure<StockTransfer>(WarehouseErrors.NotFound(request.SourceWarehouseId));
            }

            DateTime now = clock.UtcNow;
            var today = DateOnly.FromDateTime(now);
            foreach (StockTransferLineRequest line in request.Lines)
            {
                if (!line.LotId.HasValue)
                {
                    continue;
                }

                InventoryLot? lot = await lots.GetByIdAsync(line.LotId.Value, ct);
                if (lot is null)
                {
                    return Result.Failure<StockTransfer>(InventoryLotErrors.NotFound(line.LotId.Value));
                }

                if (lot.ProductId != line.ProductId)
                {
                    return Result.Failure<StockTransfer>(InventoryDocumentErrors.TransferLotProductMismatch);
                }

                if (lot.WarehouseId != request.SourceWarehouseId || !lot.IsSellable(today))
                {
                    return Result.Failure<StockTransfer>(
                        lot.WarehouseId != request.SourceWarehouseId
                            ? InventoryDocumentErrors.TransferLotWrongWarehouse
                            : InventoryDocumentErrors.TransferLotNotSellable);
                }
            }

            Result<StockTransfer> create = StockTransfer.Create(
                request.TransferNumber,
                request.SourceWarehouseId,
                request.DestinationWarehouseId,
                request.ActorUserId,
                now);

            if (create.IsFailure)
            {
                return Result.Failure<StockTransfer>(create.Error);
            }

            foreach (StockTransferLineRequest line in request.Lines)
            {
                Result added = create.Value.AddLine(line.ProductId, line.LotId, line.Quantity);
                if (added.IsFailure)
                {
                    return Result.Failure<StockTransfer>(added.Error);
                }
            }

            transfers.Add(create.Value);

            Result claim = InventoryOperationGuard.Complete(operations, replay, create.Value.Id, now);
            if (claim.IsFailure)
            {
                return Result.Failure<StockTransfer>(claim.Error);
            }
            return create;
        }, InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<StockTransferResponse>(result.Error);
        }
        return StockTransferMapping.Map(result.Value, replayed ? result.Value.Lines.Count : request.Lines.Count, replayed);
    }
}
