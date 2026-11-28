using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetActivePushSubscriptions;

internal sealed class GetActivePushSubscriptionsQueryHandler(IPushSubscriptionRepository subscriptionRepository)
    : IQueryHandler<GetActivePushSubscriptionsQuery, IReadOnlyList<PushSubscriptionResponse>>
{
    public async Task<Result<IReadOnlyList<PushSubscriptionResponse>>> Handle(
        GetActivePushSubscriptionsQuery request,
        CancellationToken cancellationToken)
    {
        int take = request.Take is < 1 or > 1000 ? 1000 : request.Take;
        IReadOnlyList<PushSubscription> rows =
            await subscriptionRepository.GetActivePageAsync(request.AfterId, take, cancellationToken);
        return Result.Success<IReadOnlyList<PushSubscriptionResponse>>(
            rows.Select(subscription => new PushSubscriptionResponse(
                subscription.Id,
                subscription.UserId,
                subscription.Endpoint,
                subscription.P256dh,
                subscription.Auth)).ToArray());
    }
}
