using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;

internal sealed class GetInventoryOperationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetInventoryOperationsQuery, PaginatedResult<InventoryOperationItemResponse>>
{
    public async Task<Result<PaginatedResult<InventoryOperationItemResponse>>> Handle(
        GetInventoryOperationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string baseSql =
            """
            FROM [inventory].[InventoryOperations] AS o
            WHERE (
                    @Search IS NULL
                    OR o.[Operation] LIKE N'%' + @Search + N'%'
                    OR o.[IdempotencyKey] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[ResourceId]) LIKE N'%' + @Search + N'%'
                  )
            """;

        var filter = new { Search = search };
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filter,
            cancellationToken: cancellationToken));

        string listSql =
            $"""
            SELECT
                o.[Id] AS {nameof(InventoryOperationItemResponse.Id)},
                o.[Operation] AS {nameof(InventoryOperationItemResponse.Operation)},
                o.[IdempotencyKey] AS {nameof(InventoryOperationItemResponse.IdempotencyKey)},
                o.[ResourceId] AS {nameof(InventoryOperationItemResponse.ResourceId)},
                o.[CreatedAtUtc] AS {nameof(InventoryOperationItemResponse.CreatedAtUtc)}
            {baseSql}
            ORDER BY o.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<InventoryOperationItemResponse> rows =
            (await connection.QueryAsync<InventoryOperationItemResponse>(new CommandDefinition(
                listSql,
                new { filter.Search, Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<InventoryOperationItemResponse>(rows, page, pageSize, totalCount);
    }
}
