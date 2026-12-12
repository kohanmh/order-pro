using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;

internal sealed class CreateStockTransferCommandHandler(
    IWarehouseRepository warehouses,
    IInventoryLotRepository lots,
    IStockTransferRepository transfers,
    IInventoryOperationRepository operations,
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

        string fingerprint = IdempotencyFingerprint.Canonical(
            request.TransferNumber,
            request.SourceWarehouseId,
            request.DestinationWarehouseId,
            string.Join(
                ';',
                request.Lines
                    .OrderBy(x => x.ProductId)
                    .ThenBy(x => x.LotId)
                    .Select(x => $"{x.ProductId:N}:{x.LotId:N}:{x.Quantity}")));

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations, "create_transfer", request.IdempotencyKey, fingerprint, cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<StockTransferResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            StockTransfer? existing = await transfers.GetWithLinesAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferNotFound(replay.ResourceId))
                : StockTransferMapping.Map(existing, existing.Lines.Count, true);
        }

        if (!await warehouses.IsActiveAsync(request.SourceWarehouseId, cancellationToken)
            || !await warehouses.IsActiveAsync(request.DestinationWarehouseId, cancellationToken))
        {
            return Result.Failure<StockTransferResponse>(WarehouseErrors.NotFound(request.SourceWarehouseId));
        }

        DateTime now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        foreach (StockTransferLineRequest line in request.Lines)
        {
            if (!line.LotId.HasValue)
            {
                continue;
            }

            InventoryLot? lot = await lots.GetAsync(line.LotId.Value, cancellationToken);
            if (lot is null)
            {
                return Result.Failure<StockTransferResponse>(InventoryLotErrors.NotFound(line.LotId.Value));
            }

            if (lot.ProductId != line.ProductId)
            {
                return Result.Failure<StockTransferResponse>(InventoryDocumentErrors.TransferLotProductMismatch);
            }

            if (lot.WarehouseId != request.SourceWarehouseId || !lot.IsSellable(today))
            {
                return Result.Failure<StockTransferResponse>(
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
            return Result.Failure<StockTransferResponse>(create.Error);
        }

        foreach (StockTransferLineRequest line in request.Lines)
        {
            Result added = create.Value.AddLine(line.ProductId, line.LotId, line.Quantity);
            if (added.IsFailure)
            {
                return Result.Failure<StockTransferResponse>(added.Error);
            }
        }

        transfers.Insert(create.Value);

        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_transfer", request.IdempotencyKey, fingerprint, create.Value.Id, now);
        if (claim.IsFailure)
        {
            return Result.Failure<StockTransferResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        return save.IsFailure
            ? Result.Failure<StockTransferResponse>(save.Error)
            : StockTransferMapping.Map(create.Value, request.Lines.Count, false);
    }
}
