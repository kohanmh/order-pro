using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.DeactivatePushSubscription;

internal sealed class DeactivatePushSubscriptionCommandHandler(
    IPushSubscriptionRepository subscriptionRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeactivatePushSubscriptionCommand>
{
    public async Task<Result> Handle(DeactivatePushSubscriptionCommand request, CancellationToken cancellationToken)
    {
        PushSubscription? subscription = await subscriptionRepository.GetAsync(request.Id, cancellationToken);
        if (subscription is null)
        {
            return Result.Failure(PushSubscriptionErrors.NotFound(request.Id));
        }

        subscription.Deactivate(dateTimeProvider.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
