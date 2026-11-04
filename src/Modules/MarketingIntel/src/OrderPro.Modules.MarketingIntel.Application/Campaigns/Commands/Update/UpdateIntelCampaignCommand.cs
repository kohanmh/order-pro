using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.Update;

public sealed record UpdateIntelCampaignCommand(
    Guid Id,
    string Title,
    string? Objective,
    Guid? SegmentId,
    decimal ControlRate,
    decimal VariantBRate,
    int FrequencyCapCount,
    int FrequencyCapHours,
    string? MessageTitle,
    string? MessageBody,
    string? VariantBTitle,
    string? VariantBBody,
    string? LandingPath,
    decimal? BudgetLimit = null,
    decimal CostPerMessage = 0,
    decimal? MinChurnScore = null,
    decimal? MinPropensityScore = null,
    Guid? RequireInStockProductId = null,
    string? Hypothesis = null,
    DateTime? ScheduledAtUtc = null,
    string? KpiName = null,
    int ConversionWindowDays = 14,
    string? ScenarioType = null) : ICommand;
