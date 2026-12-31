using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;
using OrderPro.Modules.Engagement.Domain;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Engagement.Infrastructure.Notifications;

internal sealed class NotificationPublicApiClient(INotificationSendApi api) : INotificationClient
{
    public async Task<Result<int>> EnqueuePushAsync(
        bool broadcast, IReadOnlyList<Guid> userIds, string title, string body, string? clickPath, string? mediaPath,
        string correlationId, string idempotencyKey, string accessToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return Result.Failure<int>(EngagementErrors.AccessTokenRequired);
        }

        try
        {
            Result<int> result = await api.EnqueueCampaignPushAsync(new CampaignPush(
                userIds, broadcast, title, body, clickPath, mediaPath, correlationId, idempotencyKey), cancellationToken);
            return result.IsFailure ? Result.Failure<int>(EngagementErrors.NotificationUnavailable) : result;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<int>(EngagementErrors.NotificationUnavailable);
        }
    }
}
