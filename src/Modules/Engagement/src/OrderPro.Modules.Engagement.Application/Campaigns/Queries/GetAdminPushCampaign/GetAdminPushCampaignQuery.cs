using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaign;

public sealed record GetAdminPushCampaignQuery(Guid Id) : IQuery<PushCampaignAdminResponse>;
