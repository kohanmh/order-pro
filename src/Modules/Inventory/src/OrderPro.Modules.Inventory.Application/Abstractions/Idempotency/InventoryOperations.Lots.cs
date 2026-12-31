using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;
using OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;
using OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;
using OrderPro.Modules.Inventory.Domain.Lots;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static partial class InventoryOperations
{
    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> CreateLot(
        CreateLotCommand request) =>
        Resource("create_lot", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            request.ProductId,
            request.WarehouseId,
            request.LotNumber.Trim().ToUpperInvariant(),
            request.ManufacturedAt,
            request.ExpiresAt,
            request.OpeningQuantity,
            request.UnitCost,
            request.SupplierReference));

    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> SetLotQuality(
        SetLotQualityCommand request, InventoryLotStatus status) =>
        Resource("lot_quality", request.IdempotencyKey,
            BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, request.LotId, status.ToString(), request.Reason));

    internal static Result<IdempotencyExecution<InventoryWriteModule, Result>> ReleaseReturnLot(
        ReleaseReturnLotCommand request, string inspection) =>
        Define("release_return_lot", request.IdempotencyKey,
            BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
                [request.LotId, inspection, request.InspectionOutcome],
                ["v1", request.LotId, inspection, request.InspectionOutcome]),
            operation => IdempotencyExecution<InventoryWriteModule>.Receipt(operation, IdempotencyStorage.ResourceReceipt()));
}
