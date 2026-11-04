using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.MaterializeSegment;

public sealed record MaterializeSegmentCommand(Guid SegmentId) : ICommand<int>;
