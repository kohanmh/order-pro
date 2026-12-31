using MediatR;
using OrderPro.BuildingBlocks.Application.Security;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.DeactivatePushSubscription;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetActivePushSubscriptions;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;
using OrderPro.Modules.Identity.PublicApi.Notifications;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.PublicApi;

public sealed class IdentityNotificationDirectoryApi(ISender sender, IdentityInternalOptions options)
    : IIdentityNotificationDirectoryApi
{
    private static readonly Error Unauthorized = Error.Unauthorized("Identity.InternalKey", "Internal key is required.");

    public async Task<Result<IReadOnlyList<NotificationContact>>> GetContactsAsync(
        string internalKey, IReadOnlyList<Guid> userIds, CancellationToken cancellationToken)
    {
        if (!InternalServiceKey.Matches(internalKey, options.InternalApiKey))
        {
            return Result.Failure<IReadOnlyList<NotificationContact>>(Unauthorized);
        }

        Result<IReadOnlyList<NotificationContactResponse>> result =
            await sender.Send(new GetNotificationContactsQuery(userIds), cancellationToken);
        return result.IsFailure
            ? Result.Failure<IReadOnlyList<NotificationContact>>(result.Error)
            : Result.Success<IReadOnlyList<NotificationContact>>([.. result.Value.Select(contact => new NotificationContact(
                contact.UserId, contact.Mobile, contact.Email, [.. contact.Subscriptions.Select(Map)]))]);
    }

    public async Task<Result<IReadOnlyList<NotificationSubscription>>> GetActiveSubscriptionsAsync(
        string internalKey, Guid afterId, int take, CancellationToken cancellationToken)
    {
        if (!InternalServiceKey.Matches(internalKey, options.InternalApiKey))
        {
            return Result.Failure<IReadOnlyList<NotificationSubscription>>(Unauthorized);
        }

        Result<IReadOnlyList<PushSubscriptionResponse>> result =
            await sender.Send(new GetActivePushSubscriptionsQuery(afterId, take), cancellationToken);
        return result.IsFailure
            ? Result.Failure<IReadOnlyList<NotificationSubscription>>(result.Error)
            : Result.Success<IReadOnlyList<NotificationSubscription>>([.. result.Value.Select(Map)]);
    }

    public Task<Result> DeactivateSubscriptionAsync(string internalKey, Guid subscriptionId, CancellationToken cancellationToken) =>
        InternalServiceKey.Matches(internalKey, options.InternalApiKey)
            ? sender.Send(new DeactivatePushSubscriptionCommand(subscriptionId), cancellationToken)
            : Task.FromResult(Result.Failure(Unauthorized));

    private static NotificationSubscription Map(PushSubscriptionResponse value) =>
        new(value.Id, value.UserId, value.Endpoint, value.P256dh, value.Auth);
}
