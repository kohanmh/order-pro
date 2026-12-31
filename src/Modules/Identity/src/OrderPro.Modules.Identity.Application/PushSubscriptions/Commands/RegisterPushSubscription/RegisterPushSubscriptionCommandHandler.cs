using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Data;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.RegisterPushSubscription;

internal sealed class RegisterPushSubscriptionCommandHandler(
    IUserCommandRepository userRepository,
    IPushSubscriptionCommandRepository subscriptionRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<RegisterPushSubscriptionCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RegisterPushSubscriptionCommand request, CancellationToken cancellationToken)
    {
        User? user = await userRepository.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<Guid>(UserErrors.NotFound(request.UserId));
        }

        DateTime now = dateTimeProvider.UtcNow;
        PushSubscription? existing = await subscriptionRepository.GetByEndpointAsync(request.Endpoint.Trim(), cancellationToken);
        if (existing is not null)
        {
            Result rebound = existing.Rebind(request.UserId, request.P256dh, request.Auth, now);
            if (rebound.IsFailure)
            {
                return Result.Failure<Guid>(rebound.Error);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        Result<PushSubscription> created = PushSubscription.Register(
            request.UserId,
            request.Endpoint,
            request.P256dh,
            request.Auth,
            now);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        subscriptionRepository.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
