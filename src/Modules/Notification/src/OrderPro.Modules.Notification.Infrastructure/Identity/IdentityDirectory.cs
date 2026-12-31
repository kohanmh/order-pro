using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi.Notifications;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Identity;

internal sealed class IdentityDirectory(
    IIdentityNotificationDirectoryApi api,
    IServiceScopeFactory scopes,
    IOptions<IdentityDirectoryOptions> options,
    ILogger<IdentityDirectory> logger)
    : IIdentityDirectory
{
    public async Task<Result<IReadOnlyList<DirectoryContact>>> GetContactsAsync(
        IReadOnlyList<Guid> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<DirectoryContact>>([]);
        }

        try
        {
            Result<IReadOnlyList<NotificationContact>> result = await api.GetContactsAsync(options.Value.InternalApiKey, userIds, cancellationToken);
            return result.IsFailure
                ? Result.Failure<IReadOnlyList<DirectoryContact>>(NotificationErrors.DirectoryUnavailable)
                : Result.Success<IReadOnlyList<DirectoryContact>>([.. result.Value.Select(contact => new DirectoryContact(
                    contact.UserId, contact.Mobile, contact.Email, [.. contact.Subscriptions.Select(Map)]))]);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<DirectoryContact>>(NotificationErrors.DirectoryUnavailable);
        }
    }

    public async Task<Result<IReadOnlyList<DirectorySubscription>>> GetActiveSubscriptionsAsync(
        Guid afterId, int take, CancellationToken cancellationToken = default)
    {
        try
        {
            Result<IReadOnlyList<NotificationSubscription>> result = await api.GetActiveSubscriptionsAsync(options.Value.InternalApiKey, afterId, take, cancellationToken);
            return result.IsFailure
                ? Result.Failure<IReadOnlyList<DirectorySubscription>>(NotificationErrors.DirectoryUnavailable)
                : Result.Success<IReadOnlyList<DirectorySubscription>>([.. result.Value.Select(Map)]);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<DirectorySubscription>>(NotificationErrors.DirectoryUnavailable);
        }
    }

    public async Task DeactivateSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken = default)
    {
        try
        {
            // A failed peer write must not leave tracked state in the next delivery's execution.
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            IIdentityNotificationDirectoryApi directory = scope.ServiceProvider.GetRequiredService<IIdentityNotificationDirectoryApi>();
            _ = await directory.DeactivateSubscriptionAsync(options.Value.InternalApiKey, subscriptionId, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Identity subscription deactivation failed");
        }
    }

    private static DirectorySubscription Map(NotificationSubscription value) =>
        new(value.Id, value.UserId, value.Endpoint, value.P256dh, value.Auth);
}

internal sealed class IdentityDirectoryOptions
{
    public const string SectionName = "Notification:Identity";
    public string InternalApiKey { get; init; } = string.Empty;
}
