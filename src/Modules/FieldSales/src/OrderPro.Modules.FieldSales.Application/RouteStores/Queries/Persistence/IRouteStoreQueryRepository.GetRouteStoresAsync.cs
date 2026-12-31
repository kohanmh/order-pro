using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Shared;

using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Queries.Persistence;

internal partial interface IRouteStoreQueryRepository : IQueryRepository
{
    Task<List<RouteStoreListRow>> GetRouteStoresAsync(GetRouteStoresQuery request, CancellationToken cancellationToken);
}
