using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;

public sealed record CampaignLanding(Guid Id, string LandingPath);
public sealed record GetCampaignLandingQuery(Guid Id) : IQuery<CampaignLanding>;

internal sealed class GetCampaignLandingQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<GetCampaignLandingQuery, CampaignLanding>
{
    public async Task<Result<CampaignLanding>> Handle(GetCampaignLandingQuery request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
        return campaign is null
            ? Result.Failure<CampaignLanding>(MarketingIntelErrors.NotFound)
            : new CampaignLanding(campaign.Id, campaign.LandingUrl);
    }
}
