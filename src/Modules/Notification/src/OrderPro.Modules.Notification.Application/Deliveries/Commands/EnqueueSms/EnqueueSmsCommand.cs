using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;

public sealed record EnqueueSmsCommand(
    IReadOnlyList<Guid>? UserIds,
    IReadOnlyList<string>? Mobiles,
    string Message,
    string? CorrelationId,
    string IdempotencyKey) : ICommand<int>;
