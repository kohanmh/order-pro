using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Add;

public sealed record AddModelCommand(
    string Name,
    string Version,
    string? MetricsJson,
    string? FeatureSchemaJson,
    Guid? OwnerId,
    string? Notes) : ICommand<Guid>;
