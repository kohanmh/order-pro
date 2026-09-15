using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetPublicPushMedia;

public sealed record GetPublicPushMediaQuery(string Name) : IQuery<PublicMediaKeyResponse>;
