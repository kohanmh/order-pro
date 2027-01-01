using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetSalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

internal partial interface ISalesRouteQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<SalesRouteListRow> Rows)> GetSalesRoutesAsync(int page, int pageSize, string term, Guid? salesLineId, Guid? verificationPolicyId, bool? isActive, CancellationToken cancellationToken);
}
