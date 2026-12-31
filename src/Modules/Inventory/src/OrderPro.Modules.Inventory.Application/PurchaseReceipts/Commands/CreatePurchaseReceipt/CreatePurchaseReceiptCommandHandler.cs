using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;

internal sealed class CreatePurchaseReceiptCommandHandler(
    IWarehouseCommandRepository warehouses,
    IPurchaseReceiptCommandRepository receipts,
    IBusinessIdempotency<InventoryWriteModule> operations,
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

        Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> operation = InventoryOperations.CreatePurchaseReceipt(request);
        if (operation.IsFailure)
        {
            return Result.Failure<PurchaseReceiptResponse>(operation.Error);
        }

        bool replayed = false;

        async Task<Result<PurchaseReceipt>> StageAsync(IIdempotencyReservationScope<InventoryWriteModule> scope, CancellationToken ct)
        {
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
            scope.SetCompletionTime(now);
            return create;
        }

        async Task<Result<PurchaseReceipt>> ReplayAsync(Guid resourceId, CancellationToken ct)
        {
            replayed = true;
            PurchaseReceipt? existing = await receipts.GetWithLinesAsync(resourceId, ct);
            return existing is null ? Result.Failure<PurchaseReceipt>(InventoryDocumentErrors.ReceiptNotFound(resourceId)) : Result.Success(existing);
        }

        Result<PurchaseReceipt> result = await unitOfWork.ExecuteSerializableAsync(
            ct => InventoryResourceReplay.ResolveAsync(operations, operation.Value, StageAsync, entity => entity.Id, ReplayAsync, ct),
            InventoryErrors.ConcurrencyConflict, InventoryErrors.IdempotencyConflict, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<PurchaseReceiptResponse>(result.Error);
        }
        return PurchaseReceiptMapping.Map(result.Value, replayed ? result.Value.Lines.Count : request.Lines.Count, replayed);
    }
}
