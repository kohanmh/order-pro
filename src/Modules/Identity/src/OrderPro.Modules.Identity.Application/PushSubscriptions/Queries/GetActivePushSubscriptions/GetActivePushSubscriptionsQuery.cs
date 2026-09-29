using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetActivePushSubscriptions;

public sealed record GetActivePushSubscriptionsQuery(Guid AfterId, int Take)
    : IQuery<IReadOnlyList<PushSubscriptionResponse>>;
