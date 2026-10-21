using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Edit;

public sealed record EditSegmentCommand(
    Guid Id,
    string Name,
    string? RuleJson,
    Guid? OwnerId = null,
    int? Version = null,
    string? Description = null,
    bool? IsActive = null) : ICommand;
