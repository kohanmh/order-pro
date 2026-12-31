using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

internal partial interface ISalesRouteQueryRepository : IQueryRepository
{
    Task<List<RouteRow>> SearchSalesRoutesAsync(SearchSalesRoutesQuery request, string? search, SalesRouteSearchCursor? cursor, int take, CancellationToken cancellationToken);
}
