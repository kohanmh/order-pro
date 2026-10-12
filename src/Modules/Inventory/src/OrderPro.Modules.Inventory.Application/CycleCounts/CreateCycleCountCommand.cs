using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record CreateCycleCountCommand(
    Guid ActorUserId,
    string CountNumber,
    Guid WarehouseId,
    DateTime CountedAtUtc,
    IReadOnlyList<CycleCountLineRequest> Lines,
    string IdempotencyKey) : ICommand<CycleCountResponse>;
