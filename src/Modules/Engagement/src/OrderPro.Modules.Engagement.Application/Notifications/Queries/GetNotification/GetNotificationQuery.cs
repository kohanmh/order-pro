using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

public sealed record GetNotificationQuery(Guid Id, Guid ActorId) : IQuery<NotificationInboxResponse>;
