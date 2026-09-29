using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;

public sealed record EnqueueEmailCommand(
    IReadOnlyList<Guid>? UserIds,
    IReadOnlyList<string>? Emails,
    string Subject,
    string Body,
    string? CorrelationId,
    string IdempotencyKey) : ICommand<int>;
