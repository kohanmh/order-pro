namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

public sealed record RouteStoreListItemResponse(
    Guid Id,
    int Sequence,
    bool IsActive,
    bool StoreIsActive,
    RouteStoreNamedRef Route,
    RouteStoreNamedRef Store,
    RouteStoreNamedRef Customer);
