using System.Data;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;
using OrderPro.Modules.FieldSales.Application.SalesLines;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesLines.Queries;

internal sealed partial class SalesLineQueryRepository
{
    public async Task<List<SalesLineRow>> SearchSalesLinesAsync(SearchSalesLinesQuery request, string? search, SalesLineSearchCursor? cursor, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                l.[Id],
                l.[Name],
                l.[CreatedAtUtc]
            FROM [fieldsales].SalesLines AS l
            WHERE l.[IsActive] = 1
              AND (
                    @Search IS NULL
                    OR LOWER(l.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(l.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR l.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        l.[CreatedAtUtc] = @CreatedAtUtc
                        AND l.[Id] < @Id
                    )
                  )
            ORDER BY
                l.[CreatedAtUtc] DESC,
                l.[Id] DESC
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
        var items = (await executor.QueryAsync<SalesLineRow>(QueryConsistency.Eventual, "fieldsales.SearchSalesLines.QueryAsync", sql,
                parameters,
                cancellationToken))
            .ToList();
        return items;
    }
}
