using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.PreviewPushCampaignAudience;

public sealed record PreviewPushCampaignAudienceQuery(Guid Id, string AccessToken)
    : IQuery<PushCampaignAudiencePreviewResponse>;

public sealed record PushCampaignAudiencePreviewResponse(int UserCount, int SubscriptionCount);
