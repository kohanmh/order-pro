using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.BulkTransitionOrders;

public sealed record BulkTransitionLine(Guid OrderId, string RowVersion);

public sealed record BulkTransitionResultLine(Guid OrderId, string Status, string? Error);

public sealed record BulkTransitionOrdersResponse(
    int SuccessCount,
    int SkippedCount,
    int FailedCount,
    IReadOnlyList<BulkTransitionResultLine> Lines);

public sealed record BulkTransitionOrdersCommand(
    Guid ActorUserId,
    string Action,
    string IdempotencyKey,
    string? Reason,
    IReadOnlyList<BulkTransitionLine> Lines) : ICommand<BulkTransitionOrdersResponse>;
