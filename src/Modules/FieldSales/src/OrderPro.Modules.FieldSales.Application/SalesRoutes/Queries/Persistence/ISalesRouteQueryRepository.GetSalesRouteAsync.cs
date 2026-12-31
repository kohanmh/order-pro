using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoute;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

internal partial interface ISalesRouteQueryRepository : IQueryRepository
{
    Task<SalesRouteDetailRow?> GetSalesRouteAsync(GetSalesRouteQuery request, CancellationToken cancellationToken);
}
