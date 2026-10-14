namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;

public sealed record SearchVisitorsResponse(
    IReadOnlyList<SearchVisitorResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchVisitorResponse(
    Guid Id,
    string Name);
