using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.PreviewSegment;

public sealed record PreviewSegmentCommand(Guid? SegmentId, string? RuleJson) : ICommand<SegmentPreview>;
