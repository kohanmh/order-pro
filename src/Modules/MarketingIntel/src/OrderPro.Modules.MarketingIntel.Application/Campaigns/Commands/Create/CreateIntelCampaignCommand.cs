using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.Create;

public sealed record CreateIntelCampaignCommand(
    string Title,
    string? Objective,
    IntelChannel Channel,
    Guid? SegmentId,
    decimal ControlRate,
    decimal VariantBRate,
    int FrequencyCapCount,
    int FrequencyCapHours,
    string? MessageTitle,
    string? MessageBody,
    string? VariantBTitle,
    string? VariantBBody,
    Guid? CreatedBy,
    decimal? BudgetLimit = null,
    decimal CostPerMessage = 0,
    decimal? MinChurnScore = null,
    decimal? MinPropensityScore = null,
    Guid? RequireInStockProductId = null,
    string? Hypothesis = null,
    DateTime? ScheduledAtUtc = null,
    string? KpiName = null,
    int ConversionWindowDays = 14,
    string? ScenarioType = null) : ICommand<Guid>;
