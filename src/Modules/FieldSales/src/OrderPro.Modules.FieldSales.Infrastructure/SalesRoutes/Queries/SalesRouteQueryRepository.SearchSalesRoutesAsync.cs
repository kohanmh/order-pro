using System.Data;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries;
using OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Queries;

internal sealed partial class SalesRouteQueryRepository
{
    public async Task<List<RouteRow>> SearchSalesRoutesAsync(SearchSalesRoutesQuery request, string? search, SalesRouteSearchCursor? cursor, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                r.[Id],
                r.[Name],
                r.[CreatedAtUtc]
            FROM [fieldsales].SalesRoutes AS r
            WHERE r.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(r.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR r.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        r.[CreatedAtUtc] = @CreatedAtUtc
                        AND r.[Id] < @Id
                    )
                  )
            ORDER BY
                r.[CreatedAtUtc] DESC,
                r.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new DynamicParameters(new
                {
                    Search = search,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = take
                });
        parameters.Add("CreatedAtUtc", request.All ? null : cursor?.CreatedAtUtc, DbType.DateTime2);
        var items = (await executor.QueryAsync<RouteRow>(QueryConsistency.Eventual, "fieldsales.SearchSalesRoutes.QueryAsync", sql,
                parameters,
                cancellationToken))
            .ToList();
        return items;
    }
}
