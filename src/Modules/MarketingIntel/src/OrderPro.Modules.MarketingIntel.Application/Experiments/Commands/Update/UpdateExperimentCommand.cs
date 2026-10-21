using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Update;

public sealed record UpdateExperimentCommand(
    Guid Id,
    string Name,
    string? Hypothesis,
    Guid? CampaignId = null,
    string? PrimaryMetric = null,
    string? GuardrailMetric = null) : ICommand;
