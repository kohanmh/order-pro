using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;

public sealed record SearchAdminSegmentsQuery(string? Search, int Limit, string? Cursor)
    : IQuery<SearchAdminSegmentsResponse>;

public sealed record SearchAdminSegmentsResponse(
    IReadOnlyList<SearchAdminSegmentResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchAdminSegmentResponse(Guid Id, string Name);
