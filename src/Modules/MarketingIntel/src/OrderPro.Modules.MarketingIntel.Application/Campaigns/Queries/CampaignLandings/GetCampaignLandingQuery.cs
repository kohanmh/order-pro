using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.CampaignLandings;

public sealed record GetCampaignLandingQuery(Guid Id) : IQuery<CampaignLanding>;
