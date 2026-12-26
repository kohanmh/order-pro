namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

public sealed record GetRouteStoresQuery(Guid? RouteId, string AccessToken, string SearchTerm = "")
    : IQuery<IReadOnlyList<RouteStoreListItemResponse>>;
