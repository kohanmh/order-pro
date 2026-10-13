using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;

public sealed record EnqueueSmsCommand(
    IReadOnlyList<Guid>? UserIds,
    IReadOnlyList<string>? Mobiles,
    string Message,
    string? CorrelationId,
    string IdempotencyKey,
    NotificationPurpose Purpose = NotificationPurpose.Marketing,
    string? Actor = null) : ICommand<int>;
