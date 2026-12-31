namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

internal sealed record RouteStoreListRow(
    Guid Id,
    int Sequence,
    bool IsActive,
    bool StoreIsActive,
    Guid RouteId,
    string? RouteName,
    Guid StoreId,
    Guid CustomerId);
