using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;

public sealed record GetRouteStoreQuery(Guid Id, string AccessToken) : IQuery<RouteStoreDetailResponse>;
