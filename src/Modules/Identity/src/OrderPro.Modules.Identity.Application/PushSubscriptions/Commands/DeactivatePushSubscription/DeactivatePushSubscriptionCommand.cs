using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.DeactivatePushSubscription;

public sealed record DeactivatePushSubscriptionCommand(Guid Id) : ICommand;
