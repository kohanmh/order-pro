namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;

public sealed record SearchSalesRoutesResponse(
    IReadOnlyList<SearchSalesRouteResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchSalesRouteResponse(
    Guid Id,
    string Name);
