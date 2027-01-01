using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries;
using OrderPro.Modules.MarketingIntel.Application.Journeys.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourney;

internal sealed class GetJourneyQueryHandler(IJourneysQueryRepository queries)
    : IQueryHandler<GetJourneyQuery, JourneyResponse>
{
    public async Task<Result<JourneyResponse>> Handle(GetJourneyQuery request, CancellationToken cancellationToken)
    {
        GetJourneyRow? row = await queries.GetJourneyAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<JourneyResponse>(MarketingIntelErrors.NotFound);
        }

        JourneyNamedRef? campaign = row.LinkedCampaignId is Guid campaignId
            ? new JourneyNamedRef(campaignId, row.CampaignName ?? string.Empty)
            : null;

        return new JourneyResponse(
            row.Id,
            row.Name,
            JourneyTriggerLabels.ToPersian(row.TriggerType),
            row.IsActive,
            row.DefinitionJson,
            campaign,
            row.CreatedAtUtc);
    }
}
