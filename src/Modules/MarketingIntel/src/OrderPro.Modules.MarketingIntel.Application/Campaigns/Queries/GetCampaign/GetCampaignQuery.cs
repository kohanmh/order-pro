using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

public sealed record GetCampaignQuery(Guid Id) : IQuery<CampaignDetail>;
