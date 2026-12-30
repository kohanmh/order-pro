using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Transfers.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Transfers.Queries;

internal sealed class TransfersQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : ITransfersQueryRepository
{
    public Task<StockTransferMapping.TransferRow?> GetStockTransferHeaderAsync(Guid transferId, CancellationToken cancellationToken)
    {
        string headerSql =
            $"""
            SELECT
                t.[Id] AS {nameof(StockTransferMapping.TransferRow.Id)},
                t.[TransferNumber] AS {nameof(StockTransferMapping.TransferRow.TransferNumber)},
                t.[SourceWarehouseId] AS {nameof(StockTransferMapping.TransferRow.SourceWarehouseId)},
                t.[DestinationWarehouseId] AS {nameof(StockTransferMapping.TransferRow.DestinationWarehouseId)},
                t.[Status] AS {nameof(StockTransferMapping.TransferRow.Status)},
                t.[DispatchedAtUtc] AS {nameof(StockTransferMapping.TransferRow.DispatchedAtUtc)},
                t.[ReceivedAtUtc] AS {nameof(StockTransferMapping.TransferRow.ReceivedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[StockTransferLines] AS l WHERE l.[TransferId] = t.[Id])
                    AS {nameof(StockTransferMapping.TransferRow.LineCount)},
                t.[RowVersion] AS {nameof(StockTransferMapping.TransferRow.RowVersion)},
                src.[Name] AS {nameof(StockTransferMapping.TransferRow.SourceWarehouseName)},
                dest.[Name] AS {nameof(StockTransferMapping.TransferRow.DestinationWarehouseName)}
            FROM [inventory].[StockTransfers] AS t
            INNER JOIN [inventory].[Warehouses] AS src ON src.[Id] = t.[SourceWarehouseId]
            INNER JOIN [inventory].[Warehouses] AS dest ON dest.[Id] = t.[DestinationWarehouseId]
            WHERE t.[Id] = @TransferId;
            """;
        return executor.QuerySingleOrDefaultAsync<StockTransferMapping.TransferRow>(QueryConsistency.Eventual, "inventory.GetStockTransferHeader", headerSql, new { TransferId = transferId }, cancellationToken);
    }

    public async Task<List<GetStockTransferQueryHandler.TransferLineRow>> GetStockTransferLinesAsync(Guid transferId, CancellationToken cancellationToken)
    {
        string linesSql =
            $"""
            SELECT
                l.[Id] AS {nameof(GetStockTransferQueryHandler.TransferLineRow.Id)},
                l.[ProductId] AS {nameof(GetStockTransferQueryHandler.TransferLineRow.ProductId)},
                l.[LotId] AS {nameof(GetStockTransferQueryHandler.TransferLineRow.LotId)},
                l.[Quantity] AS {nameof(GetStockTransferQueryHandler.TransferLineRow.Quantity)}
            FROM [inventory].[StockTransferLines] AS l
            WHERE l.[TransferId] = @TransferId;
            """;
        return (await executor.QueryAsync<GetStockTransferQueryHandler.TransferLineRow>(QueryConsistency.Eventual, "inventory.GetStockTransferLines", linesSql, new { TransferId = transferId }, cancellationToken)).ToList();
    }

    public Task<int> GetStockTransfersCountAsync(string? status, Guid? warehouseId, string? search, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [inventory].[StockTransfers] AS t
            INNER JOIN [inventory].[Warehouses] AS src ON src.[Id] = t.[SourceWarehouseId]
            INNER JOIN [inventory].[Warehouses] AS dest ON dest.[Id] = t.[DestinationWarehouseId]
            WHERE (@Status IS NULL OR t.[Status] = @Status)
              AND (@WarehouseId IS NULL
                   OR t.[SourceWarehouseId] = @WarehouseId
                   OR t.[DestinationWarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR t.[TransferNumber] LIKE N'%' + @Search + N'%'
                    OR t.[Status] LIKE N'%' + @Search + N'%'
                    OR src.[Name] LIKE N'%' + @Search + N'%'
                    OR dest.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), t.[Id]) LIKE N'%' + @Search + N'%'
                  )
            """;
        string countSql = $"SELECT COUNT(*) {fromSql}";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetStockTransfersCount", countSql, new { Status = status, WarehouseId = warehouseId, Search = search }, cancellationToken);
    }

    public async Task<List<StockTransferMapping.TransferRow>> GetStockTransfersRowsAsync(string? status, Guid? warehouseId, string? search, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [inventory].[StockTransfers] AS t
            INNER JOIN [inventory].[Warehouses] AS src ON src.[Id] = t.[SourceWarehouseId]
            INNER JOIN [inventory].[Warehouses] AS dest ON dest.[Id] = t.[DestinationWarehouseId]
            WHERE (@Status IS NULL OR t.[Status] = @Status)
              AND (@WarehouseId IS NULL
                   OR t.[SourceWarehouseId] = @WarehouseId
                   OR t.[DestinationWarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR t.[TransferNumber] LIKE N'%' + @Search + N'%'
                    OR t.[Status] LIKE N'%' + @Search + N'%'
                    OR src.[Name] LIKE N'%' + @Search + N'%'
                    OR dest.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), t.[Id]) LIKE N'%' + @Search + N'%'
                  )
            """;
        string listSql =
            $"""
            SELECT
                t.[Id] AS {nameof(StockTransferMapping.TransferRow.Id)},
                t.[TransferNumber] AS {nameof(StockTransferMapping.TransferRow.TransferNumber)},
                t.[SourceWarehouseId] AS {nameof(StockTransferMapping.TransferRow.SourceWarehouseId)},
                t.[DestinationWarehouseId] AS {nameof(StockTransferMapping.TransferRow.DestinationWarehouseId)},
                t.[Status] AS {nameof(StockTransferMapping.TransferRow.Status)},
                t.[DispatchedAtUtc] AS {nameof(StockTransferMapping.TransferRow.DispatchedAtUtc)},
                t.[ReceivedAtUtc] AS {nameof(StockTransferMapping.TransferRow.ReceivedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[StockTransferLines] AS l WHERE l.[TransferId] = t.[Id])
                    AS {nameof(StockTransferMapping.TransferRow.LineCount)},
                t.[RowVersion] AS {nameof(StockTransferMapping.TransferRow.RowVersion)},
                src.[Name] AS {nameof(StockTransferMapping.TransferRow.SourceWarehouseName)},
                dest.[Name] AS {nameof(StockTransferMapping.TransferRow.DestinationWarehouseName)}
            {fromSql}
            ORDER BY t.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<StockTransferMapping.TransferRow>(QueryConsistency.Eventual, "inventory.GetStockTransfersRows", listSql, new { Status = status, WarehouseId = warehouseId, Search = search, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }
}
