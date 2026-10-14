namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;

public sealed record SearchSalesLinesResponse(
    IReadOnlyList<SearchSalesLineResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchSalesLineResponse(
    Guid Id,
    string Name);
