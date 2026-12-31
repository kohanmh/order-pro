using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.PublicApi;

public interface INotificationApi
{
    Task<Result<int>> EnqueueOtpAsync(
        IReadOnlyCollection<string> mobiles,
        string code,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}
