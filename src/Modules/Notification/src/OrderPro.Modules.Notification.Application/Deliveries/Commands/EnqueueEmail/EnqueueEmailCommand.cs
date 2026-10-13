using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;

public sealed record EnqueueEmailCommand(
    IReadOnlyList<Guid>? UserIds,
    IReadOnlyList<string>? Emails,
    string Subject,
    string Body,
    string? CorrelationId,
    string IdempotencyKey,
    NotificationPurpose Purpose = NotificationPurpose.Marketing,
    string? Actor = null) : ICommand<int>;
