using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Delete;

public sealed record DeleteSegmentCommand(Guid Id) : ICommand;
