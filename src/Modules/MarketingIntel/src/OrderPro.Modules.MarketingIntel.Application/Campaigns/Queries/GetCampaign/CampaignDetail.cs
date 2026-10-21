using System.Text.Json.Serialization;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

public sealed record CampaignDetail(
    Guid Id,
    string Title,
    string Objective,
    string Channel,
    string Status,
    CampaignNamedRef? Segment,
    decimal ControlRate,
    int FrequencyCapCount,
    int FrequencyCapHours,
    string MessageTitle,
    string MessageBody,
    string VariantBTitle,
    string VariantBBody,
    decimal VariantBRate,
    Guid? CreatedBy,
    Guid? ApprovedBy,
    DateTime? ApprovedAtUtc,
    bool KillRequested,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    [property: JsonPropertyName("landingUrl")]
    string LandingPath,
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
