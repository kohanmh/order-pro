using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;

public sealed record EnqueuePushCommand(
    IReadOnlyList<Guid>? UserIds,
    bool Broadcast,
    string Title,
    string Body,
    string? ClickPath,
    string? MediaPath,
    string? CorrelationId,
    string IdempotencyKey,
    NotificationPurpose Purpose = NotificationPurpose.Marketing,
    string? Actor = null) : ICommand<int>;
