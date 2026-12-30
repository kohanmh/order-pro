using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;

internal sealed class CreatePurchaseReceiptCommandHandler(
    IWarehouseCommandRepository warehouses,
    IPurchaseReceiptCommandRepository receipts,
    IBusinessIdempotencyStore<InventoryWriteModule> operations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<CreatePurchaseReceiptCommand, PurchaseReceiptResponse>
{
    public async Task<Result<PurchaseReceiptResponse>> Handle(
        CreatePurchaseReceiptCommand request,
        CancellationToken cancellationToken)
    {
        if (request.Lines.Count is 0 or > 500)
        {
            return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.InvalidLineCount);
        }

        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.ReceiptNumber, request.WarehouseId, request.VendorBranchId, request.SupplierDocumentNumber, request.ReceivedAtUtc,
                request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotNumber, StringComparer.Ordinal)
                    .Select(x => new object?[] { x.ProductId, x.LotNumber, x.Quantity, x.ManufacturedAt, x.ExpiresAt, x.UnitCost }).ToArray()],
            ["v1", request.ReceiptNumber, request.WarehouseId, request.VendorBranchId, request.SupplierDocumentNumber, request.ReceivedAtUtc,
                string.Join(';', request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotNumber, StringComparer.Ordinal)
                    .Select(x => $"{x.ProductId:N}:{x.LotNumber}:{x.Quantity}:{x.ManufacturedAt}:{x.ExpiresAt}:{x.UnitCost}"))]);

        bool replayed = false;
        Result<PurchaseReceipt> result = await unitOfWork.ExecuteSerializableAsync<PurchaseReceipt>(async ct =>
        {
            IdempotencyDecision replay = await InventoryOperationGuard.ReserveAsync(
                operations, "create_receipt", request.IdempotencyKey, fingerprint, ct);
            if (replay.Error is not null)
            {
                return Result.Failure<PurchaseReceipt>(replay.Error);
            }

            if (replay.ShouldReplay)
            {
                replayed = true;
                PurchaseReceipt? existing = await receipts.GetWithLinesAsync(replay.ResourceId, ct);
                return existing is null ? Result.Failure<PurchaseReceipt>(InventoryDocumentErrors.ReceiptNotFound(replay.ResourceId)) : Result.Success(existing);
            }

            Warehouse? warehouse = await warehouses.GetByIdAsync(request.WarehouseId, ct);
            if (warehouse is null || !warehouse.IsActive)
            {
                return Result.Failure<PurchaseReceipt>(WarehouseErrors.NotFound(request.WarehouseId));
            }

            if (warehouse.VendorBranchId != request.VendorBranchId)
            {
                return Result.Failure<PurchaseReceipt>(InventoryDocumentErrors.WarehouseVendorBranchMismatch);
            }

            Result<PurchaseReceipt> create = PurchaseReceipt.Create(
                request.ReceiptNumber,
                request.WarehouseId,
                request.VendorBranchId,
                request.SupplierDocumentNumber,
                request.ReceivedAtUtc,
                request.ActorUserId);

            if (create.IsFailure)
            {
                return Result.Failure<PurchaseReceipt>(create.Error);
            }

            receipts.Add(create.Value);
            foreach (PurchaseReceiptLineRequest line in request.Lines)
            {
                Result<PurchaseReceiptLine> createdLine = PurchaseReceiptLine.Create(
                    create.Value.Id,
                    line.ProductId,
                    line.Quantity,
                    line.LotNumber,
                    line.ManufacturedAt,
                    line.ExpiresAt,
                    line.UnitCost);

                if (createdLine.IsFailure)
                {
                    return Result.Failure<PurchaseReceipt>(createdLine.Error);
                }

                receipts.InsertLine(createdLine.Value);
            }

            DateTime now = clock.UtcNow;
            Result claim = InventoryOperationGuard.Complete(operations, replay, create.Value.Id, now);

            if (claim.IsFailure)
            {
                return Result.Failure<PurchaseReceipt>(claim.Error);
            }
            return create;
        }, InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<PurchaseReceiptResponse>(result.Error);
        }
        return PurchaseReceiptMapping.Map(result.Value, replayed ? result.Value.Lines.Count : request.Lines.Count, replayed);
    }
}
