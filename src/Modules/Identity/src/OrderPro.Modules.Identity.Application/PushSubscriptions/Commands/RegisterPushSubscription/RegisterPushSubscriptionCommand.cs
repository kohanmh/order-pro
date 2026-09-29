using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.RegisterPushSubscription;

public sealed record RegisterPushSubscriptionCommand(
    Guid UserId,
    string Endpoint,
    string P256dh,
    string Auth) : ICommand<Guid>;
