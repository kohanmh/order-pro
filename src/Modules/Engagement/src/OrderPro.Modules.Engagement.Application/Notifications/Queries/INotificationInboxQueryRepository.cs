using OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

namespace OrderPro.Modules.Engagement.Application.Notifications.Queries;

internal interface INotificationInboxQueryRepository : IQueryRepository
{
    Task<NotificationInboxResponse?> GetAsync(Guid id, Guid actorId, CancellationToken cancellationToken);
}