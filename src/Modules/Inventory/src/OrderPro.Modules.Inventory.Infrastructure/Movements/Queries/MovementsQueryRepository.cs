using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetInventoryOperations;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Movements.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Movements.Queries;

internal sealed class MovementsQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IMovementsQueryRepository
{
    public Task<int> GetInventoryOperationsCountAsync(string? search, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [inventory].[IdempotencyRecords] AS o
            WHERE o.ScopeKey = N'global' AND o.CompletedAtUtc IS NOT NULL AND o.ResourceId IS NOT NULL AND (
                    @Search IS NULL
                    OR o.[OperationName] LIKE N'%' + @Search + N'%'
                    OR o.[IdempotencyKey] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[ResourceId]) LIKE N'%' + @Search + N'%'
                  )
            """;
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetInventoryOperationsCount", $"SELECT COUNT(*) {baseSql};", new { Search = search }, cancellationToken);
    }

    public async Task<List<InventoryOperationItemResponse>> GetInventoryOperationsRowsAsync(string? search, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [inventory].[IdempotencyRecords] AS o
            WHERE o.ScopeKey = N'global' AND o.CompletedAtUtc IS NOT NULL AND o.ResourceId IS NOT NULL AND (
                    @Search IS NULL
                    OR o.[OperationName] LIKE N'%' + @Search + N'%'
                    OR o.[IdempotencyKey] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[ResourceId]) LIKE N'%' + @Search + N'%'
                  )
            """;
        string listSql =
            $"""
            SELECT
                o.[Id] AS {nameof(InventoryOperationItemResponse.Id)},
                o.[OperationName] AS {nameof(InventoryOperationItemResponse.Operation)},
                o.[IdempotencyKey] AS {nameof(InventoryOperationItemResponse.IdempotencyKey)},
                o.[ResourceId] AS {nameof(InventoryOperationItemResponse.ResourceId)},
                o.[CompletedAtUtc] AS {nameof(InventoryOperationItemResponse.CreatedAtUtc)}
            {baseSql}
            ORDER BY o.[CompletedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<InventoryOperationItemResponse>(QueryConsistency.Eventual, "inventory.GetInventoryOperationsRows", listSql, new { Search = search, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }

    public Task<int> GetStockMovementsCountAsync(Guid? stockId, Guid? productId, Guid? warehouseId, string? movementType, DateTime? fromUtc, DateTime? toUtc, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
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
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetStockMovementsCount", countSql, new { StockId = stockId, ProductId = productId, WarehouseId = warehouseId, MovementType = movementType, FromUtc = fromUtc, ToUtc = toUtc, Search = search, HasSearch = hasSearch, HasProductMatch = hasProductMatch, ProductIds = productIds }, cancellationToken);
    }

    public async Task<List<GetStockMovementsQueryHandler.MovementRow>> GetStockMovementsRowsAsync(Guid? stockId, Guid? productId, Guid? warehouseId, string? movementType, DateTime? fromUtc, DateTime? toUtc, string? search, int hasSearch, int hasProductMatch, IReadOnlyCollection<Guid> productIds, int offset, int pageSize, CancellationToken cancellationToken)
    {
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
        string listSql =
            $"""
            SELECT
                m.[Id] AS {nameof(GetStockMovementsQueryHandler.MovementRow.Id)},
                m.[StockId] AS {nameof(GetStockMovementsQueryHandler.MovementRow.StockId)},
                s.[ProductId] AS {nameof(GetStockMovementsQueryHandler.MovementRow.ProductId)},
                s.[WarehouseId] AS {nameof(GetStockMovementsQueryHandler.MovementRow.WarehouseId)},
                w.[Name] AS {nameof(GetStockMovementsQueryHandler.MovementRow.WarehouseName)},
                m.[Quantity] AS {nameof(GetStockMovementsQueryHandler.MovementRow.Quantity)},
                m.[MovementType] AS {nameof(GetStockMovementsQueryHandler.MovementRow.MovementType)},
                m.[IdempotencyKey] AS {nameof(GetStockMovementsQueryHandler.MovementRow.IdempotencyKey)},
                m.[CorrelationId] AS {nameof(GetStockMovementsQueryHandler.MovementRow.CorrelationId)},
                m.[BalanceAfter] AS {nameof(GetStockMovementsQueryHandler.MovementRow.BalanceAfter)},
                m.[CreatedAtUtc] AS {nameof(GetStockMovementsQueryHandler.MovementRow.CreatedAtUtc)}
            {fromSql}
            ORDER BY m.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<GetStockMovementsQueryHandler.MovementRow>(QueryConsistency.Eventual, "inventory.GetStockMovementsRows", listSql, new { StockId = stockId, ProductId = productId, WarehouseId = warehouseId, MovementType = movementType, FromUtc = fromUtc, ToUtc = toUtc, Search = search, HasSearch = hasSearch, HasProductMatch = hasProductMatch, ProductIds = productIds, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }
}
