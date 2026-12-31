using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

internal partial interface ISalesRouteQueryRepository : IQueryRepository
{
    Task<List<VisitorSalesRouteResponse>> GetVisitorSalesRoutesAsync(Guid visitorId, string? search, CancellationToken cancellationToken);
}
