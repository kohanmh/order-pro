namespace OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;

public sealed record PostCycleCountCommand(
    Guid CycleCountId,
    string RowVersion,
    string IdempotencyKey) : ICommand<CycleCountResponse>;
