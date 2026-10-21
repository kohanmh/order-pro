using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Add;

public sealed record AddSegmentCommand(
    string Name,
    string? RuleJson,
    Guid? OwnerId = null,
    int? Version = null,
    string? Description = null) : ICommand<Guid>;
