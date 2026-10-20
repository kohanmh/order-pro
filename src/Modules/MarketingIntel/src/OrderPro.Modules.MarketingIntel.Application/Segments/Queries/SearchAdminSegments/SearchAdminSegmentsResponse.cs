namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;

public sealed record SearchAdminSegmentsResponse(
    IReadOnlyList<SearchAdminSegmentResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchAdminSegmentResponse(Guid Id, string Name);
