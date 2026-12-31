using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStore;
using OrderPro.Modules.FieldSales.Application.RouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;

internal partial interface IRouteStoreQueryRepository : IQueryRepository
{
    Task<RouteStoreDetailRow?> GetRouteStoreAsync(GetRouteStoreQuery request, CancellationToken cancellationToken);
}
