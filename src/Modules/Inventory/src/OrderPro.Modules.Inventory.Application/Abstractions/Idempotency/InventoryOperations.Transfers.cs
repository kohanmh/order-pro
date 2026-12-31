using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static partial class InventoryOperations
{
    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> CreateStockTransfer(
        CreateStockTransferCommand request) =>
        Resource("create_transfer", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.TransferNumber, request.SourceWarehouseId, request.DestinationWarehouseId,
                request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotId)
                    .Select(x => new object?[] { x.ProductId, x.LotId, x.Quantity }).ToArray()],
            ["v1", request.TransferNumber, request.SourceWarehouseId, request.DestinationWarehouseId,
                string.Join(';', request.Lines.OrderBy(x => x.ProductId).ThenBy(x => x.LotId)
                    .Select(x => $"{x.ProductId:N}:{x.LotId:N}:{x.Quantity}"))]));

    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> TransferTransition(
        string operation, Guid transferId, string key) =>
        Resource(operation, key, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, transferId));
}
