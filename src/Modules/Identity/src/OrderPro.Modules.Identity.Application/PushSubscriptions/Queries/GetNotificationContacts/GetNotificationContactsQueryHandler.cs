using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;

internal sealed class GetNotificationContactsQueryHandler(
    IUserRepository userRepository,
    IPushSubscriptionRepository subscriptionRepository)
    : IQueryHandler<GetNotificationContactsQuery, IReadOnlyList<NotificationContactResponse>>
{
    public async Task<Result<IReadOnlyList<NotificationContactResponse>>> Handle(
        GetNotificationContactsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids = request.UserIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        IReadOnlyList<User> users = await userRepository.GetByIdsAsync(ids, cancellationToken);
        IReadOnlyList<PushSubscription> subscriptions =
            await subscriptionRepository.GetActiveByUserIdsAsync(ids, cancellationToken);

        IReadOnlyList<NotificationContactResponse> contacts = users
            .OrderBy(user => user.Id)
            .Select(user => new NotificationContactResponse(
                user.Id,
                user.Mobile,
                user.Email,
                subscriptions
                    .Where(subscription => subscription.UserId == user.Id)
                    .Select(subscription => new PushSubscriptionResponse(
                        subscription.Id,
                        subscription.UserId,
                        subscription.Endpoint,
                        subscription.P256dh,
                        subscription.Auth))
                    .ToArray()))
            .ToArray();

        return Result.Success(contacts);
    }
}
