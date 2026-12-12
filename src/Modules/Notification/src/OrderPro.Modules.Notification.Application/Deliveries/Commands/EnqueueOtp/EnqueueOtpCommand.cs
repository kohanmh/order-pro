using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;

public sealed record EnqueueOtpCommand(
    IReadOnlyCollection<string> Mobiles,
    string Code,
    string IdempotencyKey) : ICommand<int>;
