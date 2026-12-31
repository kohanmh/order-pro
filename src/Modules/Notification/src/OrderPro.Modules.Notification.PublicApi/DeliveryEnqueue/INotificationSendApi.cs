using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.PublicApi;

public interface INotificationSendApi
{
    Task<Result<int>> EnqueueVisitSmsAsync(
        Guid userId, string message, string idempotencyKey, CancellationToken cancellationToken);
    Task<Result<int>> EnqueueCampaignPushAsync(CampaignPush request, CancellationToken cancellationToken);
}

public sealed record CampaignPush(
    IReadOnlyList<Guid> UserIds, bool Broadcast, string Title, string Body, string? ClickPath, string? MediaPath,
    string? CorrelationId, string IdempotencyKey);

public interface INotificationReminderApi
{
    Task<Result<int>> EnqueueGpsReminderAsync(string internalKey, GpsReminder request, CancellationToken cancellationToken);
}

public sealed record GpsReminder(
    IReadOnlyList<Guid> UserIds, string Title, string Body, string ClickPath, string? CorrelationId, string IdempotencyKey);

public interface INotificationSelfFollowupApi
{
    Task<Result<SelfFollowupCounts>> EnqueueAsync(
        Guid userId, SelfFollowup request, CancellationToken cancellationToken);
}

public sealed record SelfFollowup(string Title, string Message, string ClickPath, string? CorrelationId, string IdempotencyKey);

public sealed record SelfFollowupCounts(int SmsQueued, int PushQueued);
