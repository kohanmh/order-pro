namespace OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;

public sealed record CreateCycleCountCommand(
    Guid ActorUserId,
    string CountNumber,
    Guid WarehouseId,
    DateTime CountedAtUtc,
    IReadOnlyList<CycleCountLineRequest> Lines,
    string IdempotencyKey) : ICommand<CycleCountResponse>;
