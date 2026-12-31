using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.Visitors;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.GetVisitorSales;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Queries;

internal sealed partial class SalesRouteQueryRepository
{
    public async Task<List<VisitorSalesRouteResponse>> GetVisitorSalesRoutesAsync(Guid visitorId, string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT r.Id, r.Name, r.Code
            FROM [fieldsales].SalesRoutes AS r
            INNER JOIN [fieldsales].RouteVisits AS v ON v.RouteId = r.Id
            WHERE v.VisitorId = @VisitorId AND r.IsActive = 1
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(r.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Code) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            ORDER BY r.Code;
            """;

        var rows = (await executor.QueryAsync<VisitorSalesRouteResponse>(QueryConsistency.Strong, "fieldsales.GetVisitorSalesRoutes.QueryAsync", sql,
            new { VisitorId = visitorId, Search = search }, cancellationToken)).ToList();
        return rows;
    }
}
