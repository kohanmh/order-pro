using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Application.Abstractions.Identity;

public sealed record DirectorySubscription(
    Guid Id,
    Guid UserId,
    string Endpoint,
    string P256dh,
    string Auth);

public sealed record DirectoryContact(
    Guid UserId,
    string Mobile,
    string? Email,
    IReadOnlyList<DirectorySubscription> Subscriptions);

public interface IIdentityDirectory
{
    Task<Result<IReadOnlyList<DirectoryContact>>> GetContactsAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<DirectorySubscription>>> GetActiveSubscriptionsAsync(
        Guid afterId,
        int take,
        CancellationToken cancellationToken = default);

    Task DeactivateSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
}
