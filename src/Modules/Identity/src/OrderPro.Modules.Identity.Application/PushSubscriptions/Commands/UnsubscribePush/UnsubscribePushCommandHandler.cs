using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.UnsubscribePush;

public sealed record UnsubscribePushCommand(Guid UserId, string Endpoint) : ICommand;

internal sealed class UnsubscribePushCommandHandler(
    IPushSubscriptionCommandRepository subscriptions,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<UnsubscribePushCommand>
{
    public async Task<Result> Handle(UnsubscribePushCommand request, CancellationToken cancellationToken)
    {
        string endpoint = (request.Endpoint ?? string.Empty).Trim();
        if (endpoint.Length is 0 or > 500)
        {
            return Result.Failure(PushSubscriptionErrors.InvalidKeys);
        }

        PushSubscription? subscription = await subscriptions.GetByUserAndEndpointAsync(request.UserId, endpoint, cancellationToken);
        if (subscription is null)
        {
            return Result.Success();
        }

        subscription.Deactivate(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
