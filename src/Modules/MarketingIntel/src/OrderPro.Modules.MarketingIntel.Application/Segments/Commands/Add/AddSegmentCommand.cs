using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Add;

public sealed record AddSegmentCommand(string Name, string? RuleJson) : ICommand<Guid>;
