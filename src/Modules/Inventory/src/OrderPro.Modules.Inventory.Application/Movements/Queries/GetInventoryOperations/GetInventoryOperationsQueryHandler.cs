using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;

internal sealed class GetInventoryOperationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetInventoryOperationsQuery, PaginatedResult<InventoryOperationItemResponse>>
{
    public async Task<Result<PaginatedResult<InventoryOperationItemResponse>>> Handle(
        GetInventoryOperationsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string countSql = "SELECT COUNT(*) FROM [inventory].[InventoryOperations];";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            cancellationToken: cancellationToken));

        string listSql =
            $"""
            SELECT
                o.[Id] AS {nameof(InventoryOperationItemResponse.Id)},
                o.[Operation] AS {nameof(InventoryOperationItemResponse.Operation)},
                o.[IdempotencyKey] AS {nameof(InventoryOperationItemResponse.IdempotencyKey)},
                o.[ResourceId] AS {nameof(InventoryOperationItemResponse.ResourceId)},
                o.[CreatedAtUtc] AS {nameof(InventoryOperationItemResponse.CreatedAtUtc)}
            FROM [inventory].[InventoryOperations] AS o
            ORDER BY o.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<InventoryOperationItemResponse> rows =
            (await connection.QueryAsync<InventoryOperationItemResponse>(new CommandDefinition(
                listSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<InventoryOperationItemResponse>(rows, page, pageSize, totalCount);
    }
}
