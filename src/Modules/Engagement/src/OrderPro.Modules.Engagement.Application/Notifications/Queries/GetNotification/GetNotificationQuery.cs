using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

public sealed record GetNotificationQuery(Guid Id, Guid ActorId) : IQuery<PushCampaignAdminResponse>;
