using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi.Notifications;

public interface IIdentityNotificationDirectoryApi
{
    Task<Result<IReadOnlyList<NotificationContact>>> GetContactsAsync(
        string internalKey, IReadOnlyList<Guid> userIds, CancellationToken cancellationToken);
    Task<Result<IReadOnlyList<NotificationSubscription>>> GetActiveSubscriptionsAsync(
        string internalKey, Guid afterId, int take, CancellationToken cancellationToken);
    Task<Result> DeactivateSubscriptionAsync(string internalKey, Guid subscriptionId, CancellationToken cancellationToken);
}

public sealed record NotificationContact(
    Guid UserId, string Mobile, string? Email, IReadOnlyList<NotificationSubscription> Subscriptions);

public sealed record NotificationSubscription(Guid Id, Guid UserId, string Endpoint, string P256dh, string Auth);
