using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;

public sealed record EnqueuePushCommand(
    IReadOnlyList<Guid>? UserIds,
    bool Broadcast,
    string Title,
    string Body,
    string? ClickPath,
    string? MediaPath,
    string? CorrelationId,
    string IdempotencyKey) : ICommand<int>;
