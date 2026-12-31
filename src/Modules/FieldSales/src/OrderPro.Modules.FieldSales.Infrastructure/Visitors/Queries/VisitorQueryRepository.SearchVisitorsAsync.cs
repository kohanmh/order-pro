using System.Data;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorQueryRepository
{
    public async Task<List<VisitorRow>> SearchVisitorsAsync(SearchVisitorsQuery request, string? search, VisitorSearchCursor? cursor, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                p.[Id],
                p.[UserId],
                p.[Code],
                p.[CreatedAtUtc]
            FROM [fieldsales].VisitorProfiles AS p
            WHERE p.[IsActive] = 1
              AND (@SalesLineId IS NULL OR p.[SalesLineId] = @SalesLineId)
              AND (
                    @Search IS NULL
                    OR LOWER(p.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR p.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        p.[CreatedAtUtc] = @CreatedAtUtc
                        AND p.[Id] < @Id
                    )
                  )
            ORDER BY
                p.[CreatedAtUtc] DESC,
                p.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        var parameters = new DynamicParameters(new
                {
                    Search = search,
                    request.SalesLineId,
                    CreatedAtUtc = request.All ? null : cursor?.CreatedAtUtc,
                    Id = request.All ? null : cursor?.Id,
                    Take = take
                });
        parameters.Add("CreatedAtUtc", request.All ? null : cursor?.CreatedAtUtc, DbType.DateTime2);
        var items = (await executor.QueryAsync<VisitorRow>(QueryConsistency.Eventual, "fieldsales.SearchVisitors.QueryAsync", sql,
                parameters,
                cancellationToken))
            .ToList();
        return items;
    }
}
