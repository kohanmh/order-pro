using OrderPro.Modules.Inventory.Application.PurchaseReceipts;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipt;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.PurchaseReceipts.Queries;

internal sealed class PurchaseReceiptsQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IPurchaseReceiptsQueryRepository
{
    public Task<PurchaseReceiptMapping.ReceiptRow?> GetPurchaseReceiptHeaderAsync(Guid receiptId, CancellationToken cancellationToken)
    {
        string headerSql =
            $"""
            SELECT
                r.[Id] AS {nameof(PurchaseReceiptMapping.ReceiptRow.Id)},
                r.[ReceiptNumber] AS {nameof(PurchaseReceiptMapping.ReceiptRow.ReceiptNumber)},
                r.[WarehouseId] AS {nameof(PurchaseReceiptMapping.ReceiptRow.WarehouseId)},
                r.[VendorBranchId] AS {nameof(PurchaseReceiptMapping.ReceiptRow.VendorBranchId)},
                r.[Status] AS {nameof(PurchaseReceiptMapping.ReceiptRow.Status)},
                r.[ReceivedAtUtc] AS {nameof(PurchaseReceiptMapping.ReceiptRow.ReceivedAtUtc)},
                r.[PostedAtUtc] AS {nameof(PurchaseReceiptMapping.ReceiptRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[PurchaseReceiptLines] AS l WHERE l.[ReceiptId] = r.[Id])
                    AS {nameof(PurchaseReceiptMapping.ReceiptRow.LineCount)},
                r.[RowVersion] AS {nameof(PurchaseReceiptMapping.ReceiptRow.RowVersion)},
                w.[Name] AS {nameof(PurchaseReceiptMapping.ReceiptRow.WarehouseName)}
            FROM [inventory].[PurchaseReceipts] AS r
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = r.[WarehouseId]
            WHERE r.[Id] = @ReceiptId;
            """;
        return executor.QuerySingleOrDefaultAsync<PurchaseReceiptMapping.ReceiptRow>(QueryConsistency.Eventual, "inventory.GetPurchaseReceiptHeader", headerSql, new { ReceiptId = receiptId }, cancellationToken);
    }

    public async Task<List<GetPurchaseReceiptQueryHandler.LineRow>> GetPurchaseReceiptLinesAsync(Guid receiptId, CancellationToken cancellationToken)
    {
        string lineSql =
            $"""
            SELECT
                l.[Id] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.Id)},
                l.[ProductId] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.ProductId)},
                l.[Quantity] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.Quantity)},
                l.[LotNumber] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.LotNumber)},
                l.[ManufacturedAt] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.ManufacturedAt)},
                l.[ExpiresAt] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.ExpiresAt)},
                l.[UnitCost] AS {nameof(GetPurchaseReceiptQueryHandler.LineRow.UnitCost)}
            FROM [inventory].[PurchaseReceiptLines] AS l
            WHERE l.[ReceiptId] = @ReceiptId;
            """;
        return (await executor.QueryAsync<GetPurchaseReceiptQueryHandler.LineRow>(QueryConsistency.Eventual, "inventory.GetPurchaseReceiptLines", lineSql, new { ReceiptId = receiptId }, cancellationToken)).ToList();
    }

    public Task<int> GetPurchaseReceiptsCountAsync(string? status, Guid? warehouseId, string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [inventory].[PurchaseReceipts] AS r
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = r.[WarehouseId]
            WHERE (@Status IS NULL OR r.[Status] = @Status)
              AND (@WarehouseId IS NULL OR r.[WarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR r.[ReceiptNumber] LIKE N'%' + @Search + N'%'
                    OR r.[Status] LIKE N'%' + @Search + N'%'
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.[Id]) LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatch = 1 AND r.[VendorBranchId] IN @BranchIds)
                  )
            """;
        string countSql = $"SELECT COUNT(*) {fromSql}";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetPurchaseReceiptsCount", countSql, new { Status = status, WarehouseId = warehouseId, Search = search, HasBranchMatch = hasBranchMatch, BranchIds = branchIds }, cancellationToken);
    }

    public async Task<List<PurchaseReceiptMapping.ReceiptRow>> GetPurchaseReceiptsRowsAsync(string? status, Guid? warehouseId, string? search, int hasBranchMatch, IReadOnlyCollection<Guid> branchIds, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [inventory].[PurchaseReceipts] AS r
            INNER JOIN [inventory].[Warehouses] AS w ON w.[Id] = r.[WarehouseId]
            WHERE (@Status IS NULL OR r.[Status] = @Status)
              AND (@WarehouseId IS NULL OR r.[WarehouseId] = @WarehouseId)
              AND (
                    @Search IS NULL
                    OR r.[ReceiptNumber] LIKE N'%' + @Search + N'%'
                    OR r.[Status] LIKE N'%' + @Search + N'%'
                    OR w.[Name] LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.[Id]) LIKE N'%' + @Search + N'%'
                    OR (@HasBranchMatch = 1 AND r.[VendorBranchId] IN @BranchIds)
                  )
            """;
        string listSql =
            $"""
            SELECT
                r.[Id] AS {nameof(PurchaseReceiptMapping.ReceiptRow.Id)},
                r.[ReceiptNumber] AS {nameof(PurchaseReceiptMapping.ReceiptRow.ReceiptNumber)},
                r.[WarehouseId] AS {nameof(PurchaseReceiptMapping.ReceiptRow.WarehouseId)},
                r.[VendorBranchId] AS {nameof(PurchaseReceiptMapping.ReceiptRow.VendorBranchId)},
                r.[Status] AS {nameof(PurchaseReceiptMapping.ReceiptRow.Status)},
                r.[ReceivedAtUtc] AS {nameof(PurchaseReceiptMapping.ReceiptRow.ReceivedAtUtc)},
                r.[PostedAtUtc] AS {nameof(PurchaseReceiptMapping.ReceiptRow.PostedAtUtc)},
                (SELECT COUNT(*) FROM [inventory].[PurchaseReceiptLines] AS l WHERE l.[ReceiptId] = r.[Id])
                    AS {nameof(PurchaseReceiptMapping.ReceiptRow.LineCount)},
                r.[RowVersion] AS {nameof(PurchaseReceiptMapping.ReceiptRow.RowVersion)},
                w.[Name] AS {nameof(PurchaseReceiptMapping.ReceiptRow.WarehouseName)}
            {fromSql}
            ORDER BY r.[CreatedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<PurchaseReceiptMapping.ReceiptRow>(QueryConsistency.Eventual, "inventory.GetPurchaseReceiptsRows", listSql, new { Status = status, WarehouseId = warehouseId, Search = search, HasBranchMatch = hasBranchMatch, BranchIds = branchIds, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }
}
