using OrderPro.Modules.Notification.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;

namespace OrderPro.Modules.SalesAi.Infrastructure.Notification;

internal sealed class VisitSmsClient(INotificationSendApi api) : IVisitSmsClient
{
    public async Task<bool> EnqueueAsync(
        Guid userId, string message, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        try
        {
            return (await api.EnqueueVisitSmsAsync(userId, message, idempotencyKey, cancellationToken)).IsSuccess;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
