using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;

internal sealed class GetCycleCountsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCycleCountsQuery, PaginatedResult<CycleCountResponse>>
{
    public async Task<Result<PaginatedResult<CycleCountResponse>>> Handle(
        GetCycleCountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new { request.Status, request.WarehouseId, Search = search };

        const string fromSql =
            """
            FROM [inventory].[CycleCounts] AS c
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = c.[WarehouseId]
            WHERE (@Status IS NULL OR c.[Status] = @Status)
              AND (@WarehouseId IS NULL OR c.[WarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR c.[CountNumber] LIKE N'%' + @Search + N'%'
                    OR c.[Status] LIKE N'%' + @Search + N'%'
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.[Id]) LIKE N'%' + @Search + N'%'
                  )
            """;

        string countSql = $"SELECT COUNT(*) {fromSql}";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            filter,
            cancellationToken: cancellationToken));

        string listSql =
            $"""
            SELECT
                c.[Id] AS {nameof(CycleCountMapping.CountRow.Id)},
                c.[CountNumber] AS {nameof(CycleCountMapping.CountRow.CountNumber)},
                c.[WarehouseId] AS {nameof(CycleCountMapping.CountRow.WarehouseId)},
                c.[Status] AS {nameof(CycleCountMapping.CountRow.Status)},
                c.[CountedAtUtc] AS {nameof(CycleCountMapping.CountRow.CountedAtUtc)},
                c.[PostedAtUtc] AS {nameof(CycleCountMapping.CountRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[CycleCountLines] AS l WHERE l.[CycleCountId] = c.[Id])
                    AS {nameof(CycleCountMapping.CountRow.LineCount)},
                c.[RowVersion] AS {nameof(CycleCountMapping.CountRow.RowVersion)},
                w.[Name] AS {nameof(CycleCountMapping.CountRow.WarehouseName)}
            {fromSql}
            ORDER BY c.[CountedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<CycleCountMapping.CountRow> rows = (await connection.QueryAsync<CycleCountMapping.CountRow>(
            new CommandDefinition(
                listSql,
                new
                {
                    filter.Status,
                    filter.WarehouseId,
                    filter.Search,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<CycleCountResponse>(
            [.. rows.Select(row => CycleCountMapping.Map(row))],
            page,
            pageSize,
            totalCount);
    }
}
