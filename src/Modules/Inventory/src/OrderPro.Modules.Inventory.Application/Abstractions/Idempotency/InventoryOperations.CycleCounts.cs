using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static partial class InventoryOperations
{
    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> CreateCycleCount(
        CreateCycleCountCommand request) =>
        Resource("create_count", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            [request.CountNumber, request.WarehouseId, request.CountedAtUtc,
                request.Lines.OrderBy(x => x.LotId)
                    .Select(x => new object?[] { x.LotId, x.CountedQuantity, x.Reason }).ToArray()],
            ["v1", request.CountNumber, request.WarehouseId, request.CountedAtUtc,
                string.Join(';', request.Lines.OrderBy(x => x.LotId)
                    .Select(x => $"{x.LotId:N}:{x.CountedQuantity}:{x.Reason}"))]));

    internal static Result<IdempotencyExecution<InventoryWriteModule, Result<Guid>>> PostCycleCount(
        PostCycleCountCommand request) =>
        Resource("post_count", request.IdempotencyKey, BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true, request.CycleCountId));
}
