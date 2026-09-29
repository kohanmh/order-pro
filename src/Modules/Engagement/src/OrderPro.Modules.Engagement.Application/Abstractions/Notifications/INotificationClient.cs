using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Notifications;

public interface INotificationClient
{
    Task<Result<int>> EnqueuePushAsync(
        bool broadcast,
        IReadOnlyList<Guid> userIds,
        string title,
        string body,
        string? clickPath,
        string? mediaPath,
        string correlationId,
        string idempotencyKey,
        string accessToken,
        CancellationToken cancellationToken = default);
}
