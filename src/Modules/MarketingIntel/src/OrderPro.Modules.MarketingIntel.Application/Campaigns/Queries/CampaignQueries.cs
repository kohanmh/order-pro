using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;

public sealed record ListedCampaign(
    Guid Id,
    string Title,
    string Channel,
    string Status,
    DateTime UpdatedAtUtc,
    decimal? BudgetLimit,
    decimal BudgetSpent,
    decimal CostPerMessage,
    decimal? MinChurnScore,
    decimal? MinPropensityScore,
    Guid? RequireInStockProductId,
    string Hypothesis,
    DateTime? ScheduledAtUtc,
    string KpiName,
    int ConversionWindowDays,
    string ScenarioType);
public sealed record ListCampaignsQuery : IQuery<IReadOnlyList<ListedCampaign>>;

internal sealed class ListCampaignsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListCampaignsQuery, IReadOnlyList<ListedCampaign>>
{
    public async Task<Result<IReadOnlyList<ListedCampaign>>> Handle(ListCampaignsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelCampaign> rows = await store.ListCampaignsAsync(cancellationToken);
        return rows.Select(IntelReadMaps.MapCampaign).ToArray();
    }
}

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

public sealed record CampaignDetail(
    Guid Id,
    string Title,
    string Objective,
    string Channel,
    string Status,
    Guid? SegmentId,
    string MessageTitle,
    string MessageBody,
    DateTime UpdatedAtUtc,
    decimal? BudgetLimit,
    decimal BudgetSpent,
    decimal CostPerMessage,
    decimal? MinChurnScore,
    decimal? MinPropensityScore,
    Guid? RequireInStockProductId,
    string Hypothesis,
    DateTime? ScheduledAtUtc,
    string KpiName,
    int ConversionWindowDays,
    string ScenarioType);
public sealed record GetCampaignQuery(Guid Id) : IQuery<CampaignDetail>;

internal sealed class GetCampaignQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetCampaignQuery, CampaignDetail>
{
    public async Task<Result<CampaignDetail>> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
        return campaign is null
            ? Result.Failure<CampaignDetail>(MarketingIntelErrors.NotFound)
            : IntelReadMaps.MapCampaignDetail(campaign);
    }
}

internal static class IntelReadMaps
{
    public static ListedCampaign MapCampaign(IntelCampaign campaign) =>
        new(
            campaign.Id,
            campaign.Title,
            campaign.Channel.ToString(),
            campaign.Status.ToString(),
            campaign.UpdatedAtUtc,
            campaign.BudgetLimit,
            campaign.BudgetSpent,
            campaign.CostPerMessage,
            campaign.MinChurnScore,
            campaign.MinPropensityScore,
            campaign.RequireInStockProductId,
            campaign.Hypothesis,
            campaign.ScheduledAtUtc,
            campaign.KpiName,
            campaign.ConversionWindowDays,
            campaign.ScenarioType);

    public static CampaignDetail MapCampaignDetail(IntelCampaign campaign) =>
        new(
            campaign.Id,
            campaign.Title,
            campaign.Objective,
            campaign.Channel.ToString(),
            campaign.Status.ToString(),
            campaign.SegmentId,
            campaign.MessageTitle,
            campaign.MessageBody,
            campaign.UpdatedAtUtc,
            campaign.BudgetLimit,
            campaign.BudgetSpent,
            campaign.CostPerMessage,
            campaign.MinChurnScore,
            campaign.MinPropensityScore,
            campaign.RequireInStockProductId,
            campaign.Hypothesis,
            campaign.ScheduledAtUtc,
            campaign.KpiName,
            campaign.ConversionWindowDays,
            campaign.ScenarioType);
}
