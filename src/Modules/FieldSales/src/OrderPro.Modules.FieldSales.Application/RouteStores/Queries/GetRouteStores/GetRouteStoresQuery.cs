using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

public sealed record GetRouteStoresQuery(Guid? RouteId, string AccessToken)
    : IQuery<IReadOnlyList<RouteStoreListItemResponse>>;
