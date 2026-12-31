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
    IBusinessIdempotency<InventoryWriteModule> operations,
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

        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.CreateStockTransfer(request);
        if (operation.IsFailure)
        {
            return Result.Failure<StockTransferResponse>(operation.Error);
        }

        bool replayed = false;

        async Task<Result<StockTransfer>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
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

            scope.SetCompletionTime(now);
            return create;
        }

        async Task<Result<StockTransfer>> ReplayAsync(Guid resourceId, CancellationToken ct)
        {
            replayed = true;
            StockTransfer? existing = await transfers.GetWithLinesAsync(resourceId, ct);
            return existing is null ? Result.Failure<StockTransfer>(InventoryDocumentErrors.TransferNotFound(resourceId)) : Result.Success(existing);
        }

        Result<StockTransfer> result = await unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, entity => entity.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<StockTransferResponse>(result.Error);
        }
        return StockTransferMapping.Map(result.Value, replayed ? result.Value.Lines.Count : request.Lines.Count, replayed);
    }
}
