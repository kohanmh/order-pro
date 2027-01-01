namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.ReadModels;

public sealed record ListCampaignsRow(
    Guid Id,
    string Title,
    string Channel,
    string Status,
    Guid? SegmentId,
    string? SegmentName,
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
