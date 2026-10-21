using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;

public sealed record ListedCampaign(
    Guid Id,
    string Title,
    string Channel,
    string Status,
    CampaignNamedRef? Segment,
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
