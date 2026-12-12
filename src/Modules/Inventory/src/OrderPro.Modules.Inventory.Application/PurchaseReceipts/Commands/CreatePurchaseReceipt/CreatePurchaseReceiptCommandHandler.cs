using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;

internal sealed class CreatePurchaseReceiptCommandHandler(
    IWarehouseRepository warehouses,
    IPurchaseReceiptRepository receipts,
    IInventoryOperationRepository operations,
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

        string fingerprint = IdempotencyFingerprint.Canonical(
            request.ReceiptNumber,
            request.WarehouseId,
            request.VendorBranchId,
            request.SupplierDocumentNumber,
            request.ReceivedAtUtc,
            string.Join(
                ';',
                request.Lines
                    .OrderBy(x => x.ProductId)
                    .ThenBy(x => x.LotNumber, StringComparer.Ordinal)
                    .Select(x =>
                        $"{x.ProductId:N}:{x.LotNumber}:{x.Quantity}:{x.ManufacturedAt}:{x.ExpiresAt}:{x.UnitCost}")));

        IdempotencyDecision replay = await InventoryOperationGuard.EvaluateAsync(
            operations, "create_receipt", request.IdempotencyKey, fingerprint, cancellationToken);
        if (replay.Error is not null)
        {
            return Result.Failure<PurchaseReceiptResponse>(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            PurchaseReceipt? existing = await receipts.GetWithLinesAsync(replay.ResourceId, cancellationToken);
            return existing is null
                ? Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.ReceiptNotFound(replay.ResourceId))
                : PurchaseReceiptMapping.Map(existing, existing.Lines.Count, true);
        }

        Warehouse? warehouse = await warehouses.GetAsync(request.WarehouseId, cancellationToken);
        if (warehouse is null || !warehouse.IsActive)
        {
            return Result.Failure<PurchaseReceiptResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        if (warehouse.VendorBranchId != request.VendorBranchId)
        {
            return Result.Failure<PurchaseReceiptResponse>(InventoryDocumentErrors.WarehouseVendorBranchMismatch);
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
            return Result.Failure<PurchaseReceiptResponse>(create.Error);
        }

        receipts.Insert(create.Value);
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
                return Result.Failure<PurchaseReceiptResponse>(createdLine.Error);
            }

            receipts.InsertLine(createdLine.Value);
        }

        DateTime now = clock.UtcNow;
        Result<InventoryOperation> claim = InventoryOperation.Create(
            "create_receipt",
            request.IdempotencyKey,
            fingerprint,
            create.Value.Id,
            now);

        if (claim.IsFailure)
        {
            return Result.Failure<PurchaseReceiptResponse>(claim.Error);
        }

        operations.Insert(claim.Value);
        Result save = await unitOfWork.SaveAsync(
            InventoryErrors.ConcurrencyConflict,
            InventoryErrors.IdempotencyConflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<PurchaseReceiptResponse>(save.Error)
            : PurchaseReceiptMapping.Map(create.Value, request.Lines.Count, false);
    }
}
