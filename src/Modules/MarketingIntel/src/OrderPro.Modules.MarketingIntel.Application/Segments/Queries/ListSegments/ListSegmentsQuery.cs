using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.ListSegments;

public sealed record ListSegmentsQuery : IQuery<IReadOnlyList<ListedSegment>>;
