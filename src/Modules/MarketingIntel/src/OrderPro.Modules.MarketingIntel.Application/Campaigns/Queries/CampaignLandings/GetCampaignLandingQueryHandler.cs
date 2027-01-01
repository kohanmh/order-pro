using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.CampaignLandings;

internal sealed class GetCampaignLandingQueryHandler(ICampaignsQueryRepository queries)
    : IQueryHandler<GetCampaignLandingQuery, CampaignLanding>
{
    public async Task<Result<CampaignLanding>> Handle(GetCampaignLandingQuery request, CancellationToken cancellationToken)
    {
        CampaignLanding? campaign = await queries.GetLandingAsync(request.Id, cancellationToken);
        return campaign is null ? Result.Failure<CampaignLanding>(MarketingIntelErrors.NotFound) : campaign;
    }
}
