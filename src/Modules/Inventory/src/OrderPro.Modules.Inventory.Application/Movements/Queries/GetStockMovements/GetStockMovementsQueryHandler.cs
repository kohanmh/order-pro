using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

internal sealed class GetStockMovementsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog)
    : IQueryHandler<GetStockMovementsQuery, PaginatedResult<StockMovementResponse>>
{
    public async Task<Result<PaginatedResult<StockMovementResponse>>> Handle(
        GetStockMovementsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid[] matchedProductIds = [];
        if (term.Length > 0)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(term, includeInactive: true, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new
        {
            request.StockId,
            request.ProductId,
            request.WarehouseId,
            request.MovementType,
            request.FromUtc,
            request.ToUtc,
            Search = term,
            HasSearch = hasSearch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
        };

        const string fromSql =
            """
            FROM [inventory].[StockMovements] AS m
            INNER JOIN [inventory].[Stocks] AS s ON s.[Id] = m.[StockId]
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = s.[WarehouseId]
            WHERE (@StockId IS NULL OR m.[StockId] = @StockId)
              AND (@ProductId IS NULL OR s.[ProductId] = @ProductId)
              AND (@WarehouseId IS NULL OR s.[WarehouseId] = @WarehouseId)
              AND (@MovementType IS NULL OR m.[MovementType] = @MovementType)
              AND (@FromUtc IS NULL OR m.[CreatedAtUtc] >= @FromUtc)
              AND (@ToUtc IS NULL OR m.[CreatedAtUtc] <= @ToUtc)
              AND (
                    @HasSearch = 0
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR w.[Code] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.[StockId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'
                    OR m.[IdempotencyKey] LIKE N'%' + @Search + N'%'
                    OR m.[MovementType] LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND s.[ProductId] IN @ProductIds)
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
                m.[Id] AS {nameof(MovementRow.Id)},
                m.[StockId] AS {nameof(MovementRow.StockId)},
                s.[ProductId] AS {nameof(MovementRow.ProductId)},
                s.[WarehouseId] AS {nameof(MovementRow.WarehouseId)},
                w.[Name] AS {nameof(MovementRow.WarehouseName)},
                m.[Quantity] AS {nameof(MovementRow.Quantity)},
                m.[MovementType] AS {nameof(MovementRow.MovementType)},
                m.[IdempotencyKey] AS {nameof(MovementRow.IdempotencyKey)},
                m.[CorrelationId] AS {nameof(MovementRow.CorrelationId)},
                m.[BalanceAfter] AS {nameof(MovementRow.BalanceAfter)},
                m.[CreatedAtUtc] AS {nameof(MovementRow.CreatedAtUtc)}
            {fromSql}
            ORDER BY m.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<MovementRow> rows = (await connection.QueryAsync<MovementRow>(new CommandDefinition(
            listSql,
            new
            {
                request.StockId,
                request.ProductId,
                request.WarehouseId,
                request.MovementType,
                request.FromUtc,
                request.ToUtc,
                filter.Search,
                filter.HasSearch,
                filter.HasProductMatch,
                filter.ProductIds,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            },
            cancellationToken: cancellationToken))).AsList();

        Guid[] productIds = [.. rows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<StockMovementResponse> items =
        [
            .. rows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new StockMovementResponse(
                    row.Id,
                    row.StockId,
                    row.ProductId,
                    row.WarehouseId,
                    product?.Name ?? string.Empty,
                    row.WarehouseName,
                    row.Quantity,
                    row.MovementType,
                    Direction(row.MovementType),
                    row.IdempotencyKey,
                    row.CorrelationId,
                    row.BalanceAfter,
                    row.CreatedAtUtc);
            })
        ];

        return new PaginatedResult<StockMovementResponse>(items, page, pageSize, totalCount);
    }

    private static string Direction(string movementType) => movementType switch
    {
        "receipt" or "transfer_in" or "release" or "route_settlement" => "in",
        "transfer_out" or "issue" or "damage" or "route_settlement_damaged" => "out",
        _ => "neutral"
    };

    private sealed record MovementRow(
        Guid Id,
        Guid StockId,
        Guid ProductId,
        Guid WarehouseId,
        string WarehouseName,
        decimal Quantity,
        string MovementType,
        string IdempotencyKey,
        Guid CorrelationId,
        decimal BalanceAfter,
        DateTime CreatedAtUtc);
}
