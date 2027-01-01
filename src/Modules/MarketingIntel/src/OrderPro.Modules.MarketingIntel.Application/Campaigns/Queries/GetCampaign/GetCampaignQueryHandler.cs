using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

internal sealed class GetCampaignQueryHandler(ICampaignsQueryRepository queries)
    : IQueryHandler<GetCampaignQuery, CampaignDetail>
{
    public async Task<Result<CampaignDetail>> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        GetCampaignRow? row = await queries.GetCampaignAsync(request.Id, cancellationToken);

        return row is null
            ? Result.Failure<CampaignDetail>(MarketingIntelErrors.NotFound)
            : new CampaignDetail(
                row.Id,
                row.Title,
                row.Objective,
                row.Channel,
                row.Status,
                NamedOrNull(row.SegmentId, row.SegmentName),
                row.ControlRate,
                row.FrequencyCapCount,
                row.FrequencyCapHours,
                row.MessageTitle,
                row.MessageBody,
                row.VariantBTitle,
                row.VariantBBody,
                row.VariantBRate,
                row.CreatedBy,
                row.ApprovedBy,
                row.ApprovedAtUtc,
                row.KillRequested,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                row.LandingPath,
                row.BudgetLimit,
                row.BudgetSpent,
                row.CostPerMessage,
                row.MinChurnScore,
                row.MinPropensityScore,
                row.RequireInStockProductId,
                row.Hypothesis,
                row.ScheduledAtUtc,
                row.KpiName,
                row.ConversionWindowDays,
                row.ScenarioType);
    }

    private static CampaignNamedRef? NamedOrNull(Guid? id, string? name) =>
        id is Guid value && value != Guid.Empty
            ? new CampaignNamedRef(value, name ?? string.Empty)
            : null;
}
