using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.DeactivatePushSubscription;

internal sealed class DeactivatePushSubscriptionCommandHandler(
    IPushSubscriptionCommandRepository subscriptionRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DeactivatePushSubscriptionCommand>
{
    public async Task<Result> Handle(DeactivatePushSubscriptionCommand request, CancellationToken cancellationToken)
    {
        PushSubscription? subscription = await subscriptionRepository.GetByIdAsync(request.Id, cancellationToken);
        if (subscription is null)
        {
            return Result.Failure(PushSubscriptionErrors.NotFound(request.Id));
        }

        subscription.Deactivate(dateTimeProvider.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
