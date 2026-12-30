using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

internal sealed class StocksQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IStocksQueryRepository
{
    public Task<AvailableStockResponse?> GetAvailableStockAsync(Guid productId, Guid warehouseId, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT
                s.[ProductId] AS {nameof(AvailableStockResponse.ProductId)},
                s.[WarehouseId] AS {nameof(AvailableStockResponse.WarehouseId)},
                s.[OnHandQuantity] AS {nameof(AvailableStockResponse.OnHand)},
                s.[ReservedQuantity] AS {nameof(AvailableStockResponse.Reserved)},
                s.[QuarantinedQuantity] AS {nameof(AvailableStockResponse.Quarantined)},
                CASE
                    WHEN s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity] < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity]
                END AS {nameof(AvailableStockResponse.Available)}
            FROM [inventory].[Stocks] AS s
            WHERE s.[IsActive] = 1
              AND s.[ProductId] = @ProductId
              AND s.[WarehouseId] = @WarehouseId;
            """;
        return executor.QuerySingleOrDefaultAsync<AvailableStockResponse>(QueryConsistency.Strong, "inventory.GetAvailableStock", sql, new { ProductId = productId, WarehouseId = warehouseId }, cancellationToken);
    }

    public Task<AvailableStockResponse?> GetBulkAvailableStockAsync(Guid productId, Guid warehouseId, CancellationToken cancellationToken)
    {
        string sql =
           $"""
            SELECT
                s.[ProductId] AS {nameof(AvailableStockResponse.ProductId)},
                s.[WarehouseId] AS {nameof(AvailableStockResponse.WarehouseId)},
                s.[OnHandQuantity] AS {nameof(AvailableStockResponse.OnHand)},
                s.[ReservedQuantity] AS {nameof(AvailableStockResponse.Reserved)},
                s.[QuarantinedQuantity] AS {nameof(AvailableStockResponse.Quarantined)},
                CASE
                    WHEN s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity] < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity]
                END AS {nameof(AvailableStockResponse.Available)}
            FROM [inventory].[Stocks] AS s
            WHERE s.[ProductId] = @ProductId AND s.[WarehouseId] = @WarehouseId;
            """;
        return executor.QuerySingleOrDefaultAsync<AvailableStockResponse>(QueryConsistency.Strong, "inventory.GetBulkAvailableStock", sql, new { ProductId = productId, WarehouseId = warehouseId }, cancellationToken);
    }

    public Task<GetStocksQueryHandler.StockRow?> GetStockAsync(Guid stockId, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            {InventoryStockReadSql.Select}
            WHERE s.Id = @StockId;
            """;
        return executor.QuerySingleOrDefaultAsync<GetStocksQueryHandler.StockRow>(QueryConsistency.Eventual, "inventory.GetStock", sql, new { StockId = stockId }, cancellationToken);
    }

    public Task<int> GetStocksCountAsync(Guid? warehouseId, Guid? productId, int hasSearch, int hasProductMatch, int hasWarehouseMatch, IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken)
    {
        const string filterSql =
            """
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
              AND (
                    @HasSearch = 0
                    OR (@HasProductMatch = 1 AND s.ProductId IN @ProductIds)
                    OR (@HasWarehouseMatch = 1 AND s.WarehouseId IN @WarehouseIds)
                  )
            """;
        string countSql = $"SELECT COUNT(*) FROM [inventory].Stocks AS s {filterSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetStocksCount", countSql, new { WarehouseId = warehouseId, ProductId = productId, HasSearch = hasSearch, HasProductMatch = hasProductMatch, HasWarehouseMatch = hasWarehouseMatch, ProductIds = productIds, WarehouseIds = warehouseIds }, cancellationToken);
    }

    public async Task<List<GetStocksQueryHandler.StockRow>> GetStocksRowsAsync(Guid? warehouseId, Guid? productId, int hasSearch, int hasProductMatch, int hasWarehouseMatch, IReadOnlyCollection<Guid> productIds, IReadOnlyCollection<Guid> warehouseIds, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string filterSql =
            """
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
              AND (
                    @HasSearch = 0
                    OR (@HasProductMatch = 1 AND s.ProductId IN @ProductIds)
                    OR (@HasWarehouseMatch = 1 AND s.WarehouseId IN @WarehouseIds)
                  )
            """;
        string dataSql =
            $"""
            {InventoryStockReadSql.Select}
            {filterSql}
            ORDER BY w.Name, s.ProductId, s.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<GetStocksQueryHandler.StockRow>(QueryConsistency.Eventual, "inventory.GetStocksRows", dataSql, new { WarehouseId = warehouseId, ProductId = productId, HasSearch = hasSearch, HasProductMatch = hasProductMatch, HasWarehouseMatch = hasWarehouseMatch, ProductIds = productIds, WarehouseIds = warehouseIds, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }

    public async Task<List<GetStocksQueryHandler.WarehouseMatchRow>> GetStocksWarehouseMatchesAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT w.Id, w.Name, w.Code, w.VendorBranchId
            FROM [inventory].Warehouses AS w
            """;
        return (await executor.QueryAsync<GetStocksQueryHandler.WarehouseMatchRow>(QueryConsistency.Eventual, "inventory.GetStocksWarehouseMatches", sql, null, cancellationToken)).ToList();
    }

    public Task<decimal?> GetStoreProductAvailabilityAsync(Guid productId, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken)
    {
        const string stockSql =
            """
            SELECT
                SUM(
                    CASE
                        WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                        THEN CAST(0 AS decimal(12,2))
                        ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                    END)
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.ProductId = @ProductId
              AND s.WarehouseId IN @WarehouseIds;
            """;
        return executor.QuerySingleOrDefaultAsync<decimal?>(QueryConsistency.Strong, "inventory.GetStoreProductAvailability", stockSql, new { ProductId = productId, WarehouseIds = warehouseIds }, cancellationToken);
    }

    public async Task<List<Guid>> LoadWarehouseIdsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                w.Id
            FROM [inventory].Warehouses AS w
            WHERE w.IsActive = 1
              AND w.VendorBranchId IN @VendorBranchIds
            ORDER BY w.Code, w.Id;
            """;
        return (await executor.QueryAsync<Guid>(QueryConsistency.Strong, "inventory.LoadWarehouseIds", sql, new { VendorBranchIds = vendorBranchIds }, cancellationToken)).ToList();
    }

    public async Task<List<GetStoreProductsAvailabilityQueryHandler.StockRow>> GetStoreProductsAvailabilityAsync(IReadOnlyCollection<Guid> warehouseIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        const string stockSql =
            """
            SELECT
                s.ProductId,
                SUM(
                    CASE
                        WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                        THEN CAST(0 AS decimal(12,2))
                        ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                    END) AS Available
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.WarehouseId IN @WarehouseIds
              AND s.ProductId IN @ProductIds
            GROUP BY s.ProductId;
            """;
        return (await executor.QueryAsync<GetStoreProductsAvailabilityQueryHandler.StockRow>(QueryConsistency.Strong, "inventory.GetStoreProductsAvailability", stockSql, new { WarehouseIds = warehouseIds, ProductIds = productIds }, cancellationToken)).ToList();
    }

    public Task<bool> SearchWarehouseProductsWarehouseExistsAsync(Guid warehouseId, CancellationToken cancellationToken)
    {
        return executor.QuerySingleOrDefaultAsync<bool>(QueryConsistency.Strong, "inventory.SearchWarehouseProductsWarehouseExists", """
                SELECT CAST(1 AS bit)
                FROM [inventory].Warehouses AS w
                WHERE w.[Id] = @WarehouseId
                  AND w.[IsActive] = 1;
                """, new { WarehouseId = warehouseId }, cancellationToken);
    }

    public async Task<List<SearchWarehouseProductsQueryHandler.ProductRow>> SearchWarehouseProductsRowsAsync(Guid warehouseId, int hasProductFilter, IReadOnlyCollection<Guid> productIds, Guid? cursorId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.[ProductId]
            FROM [inventory].Stocks AS s
            WHERE s.[WarehouseId] = @WarehouseId
              AND s.[IsActive] = 1
              AND (@HasProductFilter = 0 OR s.[ProductId] IN @ProductIds)
              AND (
                    @CursorId IS NULL
                    OR s.[ProductId] > @CursorId
                  )
            ORDER BY
                s.[ProductId] ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        return (await executor.QueryAsync<SearchWarehouseProductsQueryHandler.ProductRow>(QueryConsistency.Strong, "inventory.SearchWarehouseProductsRows", sql, new { WarehouseId = warehouseId, HasProductFilter = hasProductFilter, ProductIds = productIds, CursorId = cursorId, Take = take }, cancellationToken)).ToList();
    }
}
