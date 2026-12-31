using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static partial class InventoryOperations
{
    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> CreatePurchaseReceipt(
        CreatePurchaseReceiptCommand request) =>
        Resource("create_receipt", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.ReceiptNumber, request.WarehouseId, request.VendorBranchId, request.SupplierDocumentNumber, request.ReceivedAtUtc,
                request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotNumber, StringComparer.Ordinal)
                    .Select(x => new object?[] { x.ProductId, x.LotNumber, x.Quantity, x.ManufacturedAt, x.ExpiresAt, x.UnitCost }).ToArray()],
            ["v1", request.ReceiptNumber, request.WarehouseId, request.VendorBranchId, request.SupplierDocumentNumber, request.ReceivedAtUtc,
                string.Join(';', request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotNumber, StringComparer.Ordinal)
                    .Select(x => $"{x.ProductId:N}:{x.LotNumber}:{x.Quantity}:{x.ManufacturedAt}:{x.ExpiresAt}:{x.UnitCost}"))]));

    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> PostPurchaseReceipt(
        PostPurchaseReceiptCommand request) =>
        Resource("post_receipt", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, request.ReceiptId));
}
