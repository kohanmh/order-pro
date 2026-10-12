using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

public sealed record PostCycleCountCommand(
    Guid CycleCountId, string RowVersion, string IdempotencyKey) : ICommand<CycleCountResponse>;
