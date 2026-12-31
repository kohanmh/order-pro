using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Notifications;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.FieldSales.Infrastructure.Notifications;

internal sealed class VisitorGpsReminderNotifier(
    INotificationReminderApi api,
    IOptions<FieldSalesNotificationOptions> options) : IVisitorGpsReminderNotifier
{
    public async Task<Result> SendAsync(
        VisitorGpsReminderNotification notification,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Result<int> result = await api.EnqueueGpsReminderAsync(options.Value.InternalApiKey, new GpsReminder(
                notification.UserIds, notification.Title, notification.Body, notification.ClickPath,
                notification.CorrelationId, notification.IdempotencyKey), cancellationToken);
            return result.IsSuccess ? Result.Success() : Result.Failure(VisitorErrors.NotificationUnavailable);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(VisitorErrors.NotificationUnavailable);
        }
    }
}
