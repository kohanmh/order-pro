using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Abstractions.Notifications;

public sealed record VisitorGpsReminderNotification(
    IReadOnlyList<Guid> UserIds,
    string Title,
    string Body,
    string ClickPath,
    string CorrelationId,
    string IdempotencyKey);

public interface IVisitorGpsReminderNotifier
{
    Task<Result> SendAsync(
        VisitorGpsReminderNotification notification,
        CancellationToken cancellationToken = default);
}
