using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Update;

public sealed record UpdateModelCommand(
    Guid Id,
    string Name,
    string Version,
    string? MetricsJson,
    string? FeatureSchemaJson,
    Guid? OwnerId,
    string? Notes) : ICommand;
