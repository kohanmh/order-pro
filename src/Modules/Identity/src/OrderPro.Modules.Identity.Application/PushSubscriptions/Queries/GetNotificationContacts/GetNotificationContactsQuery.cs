using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;

public sealed record GetNotificationContactsQuery(IReadOnlyList<Guid> UserIds) : IQuery<IReadOnlyList<NotificationContactResponse>>;

public sealed record NotificationContactResponse(
    Guid UserId,
    string Mobile,
    string? Email,
    IReadOnlyList<PushSubscriptionResponse> Subscriptions);

public sealed record PushSubscriptionResponse(
    Guid Id,
    Guid UserId,
    string Endpoint,
    string P256dh,
    string Auth);
