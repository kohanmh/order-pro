using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;

internal sealed class GetNotificationContactsQueryHandler(
    IPushSubscriptionAdminQueryRepository queries)
    : IQueryHandler<GetNotificationContactsQuery, IReadOnlyList<NotificationContactResponse>>
{
    public async Task<Result<IReadOnlyList<NotificationContactResponse>>> Handle(
        GetNotificationContactsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids = request.UserIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        IReadOnlyList<NotificationContactRow> users = await queries.GetContactsAsync(ids, cancellationToken);
        IReadOnlyList<PushSubscriptionResponse> subscriptions =
            await queries.GetActiveByUserIdsAsync(ids, cancellationToken);

        IReadOnlyList<NotificationContactResponse> contacts = users
            .OrderBy(user => user.Id)
            .Select(user => new NotificationContactResponse(
                user.Id,
                user.Mobile,
                user.Email,
                subscriptions
                    .Where(subscription => subscription.UserId == user.Id)
                    .ToArray()))
            .ToArray();

        return Result.Success(contacts);
    }
}
