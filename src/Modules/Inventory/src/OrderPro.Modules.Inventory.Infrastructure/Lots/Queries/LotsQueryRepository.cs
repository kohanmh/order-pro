using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLot;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Lots.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Lots.Queries;

internal sealed class LotsQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : ILotsQueryRepository
{
    public Task<InventoryLotMapping.LotRow?> GetLotAsync(Guid lotId, CancellationToken cancellationToken)
    {
        string sql =
           $"""
            SELECT
                l.[Id] AS {nameof(InventoryLotMapping.LotRow.Id)},
                l.[ProductId] AS {nameof(InventoryLotMapping.LotRow.ProductId)},
                l.[WarehouseId] AS {nameof(InventoryLotMapping.LotRow.WarehouseId)},
                l.[LotNumber] AS {nameof(InventoryLotMapping.LotRow.LotNumber)},
                l.[ManufacturedAt] AS {nameof(InventoryLotMapping.LotRow.ManufacturedAt)},
                l.[ExpiresAt] AS {nameof(InventoryLotMapping.LotRow.ExpiresAt)},
                l.[Quantity] AS {nameof(InventoryLotMapping.LotRow.Quantity)},
                l.[ReservedQuantity] AS {nameof(InventoryLotMapping.LotRow.ReservedQuantity)},
                CASE
                    WHEN l.[Quantity] - l.[ReservedQuantity] < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE l.[Quantity] - l.[ReservedQuantity]
                END AS {nameof(InventoryLotMapping.LotRow.AvailableQuantity)},
                l.[UnitCost] AS {nameof(InventoryLotMapping.LotRow.UnitCost)},
                l.[Status] AS {nameof(InventoryLotMapping.LotRow.Status)},
                l.[SupplierReference] AS {nameof(InventoryLotMapping.LotRow.SupplierReference)},
                l.[QuarantineReason] AS {nameof(InventoryLotMapping.LotRow.QuarantineReason)},
                l.[RowVersion] AS {nameof(InventoryLotMapping.LotRow.RowVersion)},
                w.[Name] AS {nameof(InventoryLotMapping.LotRow.WarehouseName)}
            FROM [inventory].[InventoryLots] AS l
            LEFT JOIN [inventory].[Warehouses] AS w ON w.[Id] = l.[WarehouseId]
            WHERE l.[Id] = @LotId;
            """;
        return executor.QuerySingleOrDefaultAsync<InventoryLotMapping.LotRow>(QueryConsistency.Eventual, "inventory.GetLot", sql, new { LotId = lotId }, cancellationToken);
    }

    public Task<int> GetLotsCountAsync(Guid? warehouseId, Guid? productId, string? status, DateTime? expiresFromUtc, DateTime? expiresToUtc, string? search, int hasProductMatch, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [inventory].InventoryLots AS l
            LEFT JOIN [inventory].Warehouses AS w ON w.Id = l.WarehouseId
            WHERE (@WarehouseId IS NULL OR l.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR l.ProductId = @ProductId)
              AND (@Status IS NULL OR l.Status = @Status)
              AND (@ExpiresFromUtc IS NULL OR l.ExpiresAt >= @ExpiresFromUtc)
              AND (@ExpiresToUtc IS NULL OR l.ExpiresAt < DATEADD(day, 1, @ExpiresToUtc))
              AND (
                    @Search IS NULL
                    OR l.LotNumber LIKE N'%' + @Search + N'%'
                    OR l.Status LIKE N'%' + @Search + N'%'
                    OR ISNULL(w.Name, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.SupplierReference, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.QuarantineReason, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND l.ProductId IN @ProductIds)
                  )
            """;
        string countSql = $"SELECT COUNT(*) {baseSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "inventory.GetLotsCount", countSql, new { WarehouseId = warehouseId, ProductId = productId, Status = status, ExpiresFromUtc = expiresFromUtc, ExpiresToUtc = expiresToUtc, Search = search, HasProductMatch = hasProductMatch, ProductIds = productIds }, cancellationToken);
    }

    public async Task<List<InventoryLotMapping.LotRow>> GetLotsRowsAsync(Guid? warehouseId, Guid? productId, string? status, DateTime? expiresFromUtc, DateTime? expiresToUtc, string? search, int hasProductMatch, IReadOnlyCollection<Guid> productIds, int offset, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [inventory].InventoryLots AS l
            LEFT JOIN [inventory].Warehouses AS w ON w.Id = l.WarehouseId
            WHERE (@WarehouseId IS NULL OR l.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR l.ProductId = @ProductId)
              AND (@Status IS NULL OR l.Status = @Status)
              AND (@ExpiresFromUtc IS NULL OR l.ExpiresAt >= @ExpiresFromUtc)
              AND (@ExpiresToUtc IS NULL OR l.ExpiresAt < DATEADD(day, 1, @ExpiresToUtc))
              AND (
                    @Search IS NULL
                    OR l.LotNumber LIKE N'%' + @Search + N'%'
                    OR l.Status LIKE N'%' + @Search + N'%'
                    OR ISNULL(w.Name, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.SupplierReference, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.QuarantineReason, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR (@HasProductMatch = 1 AND l.ProductId IN @ProductIds)
                  )
            """;
        string dataSql =
            $"""
            SELECT
                l.[Id] AS {nameof(InventoryLotMapping.LotRow.Id)},
                l.[ProductId] AS {nameof(InventoryLotMapping.LotRow.ProductId)},
                l.[WarehouseId] AS {nameof(InventoryLotMapping.LotRow.WarehouseId)},
                l.[LotNumber] AS {nameof(InventoryLotMapping.LotRow.LotNumber)},
                l.[ManufacturedAt] AS {nameof(InventoryLotMapping.LotRow.ManufacturedAt)},
                l.[ExpiresAt] AS {nameof(InventoryLotMapping.LotRow.ExpiresAt)},
                l.[Quantity] AS {nameof(InventoryLotMapping.LotRow.Quantity)},
                l.[ReservedQuantity] AS {nameof(InventoryLotMapping.LotRow.ReservedQuantity)},
                CASE
                    WHEN l.[Quantity] - l.[ReservedQuantity] < 0 THEN CAST(0 AS decimal(12,2))
                    ELSE l.[Quantity] - l.[ReservedQuantity]
                END AS {nameof(InventoryLotMapping.LotRow.AvailableQuantity)},
                l.[UnitCost] AS {nameof(InventoryLotMapping.LotRow.UnitCost)},
                l.[Status] AS {nameof(InventoryLotMapping.LotRow.Status)},
                l.[SupplierReference] AS {nameof(InventoryLotMapping.LotRow.SupplierReference)},
                l.[QuarantineReason] AS {nameof(InventoryLotMapping.LotRow.QuarantineReason)},
                l.[RowVersion] AS {nameof(InventoryLotMapping.LotRow.RowVersion)},
                w.[Name] AS {nameof(InventoryLotMapping.LotRow.WarehouseName)}
            {baseSql}
            ORDER BY l.[ExpiresAt], l.[ReceivedAtUtc], l.[Id]
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return (await executor.QueryAsync<InventoryLotMapping.LotRow>(QueryConsistency.Eventual, "inventory.GetLotsRows", dataSql, new { WarehouseId = warehouseId, ProductId = productId, Status = status, ExpiresFromUtc = expiresFromUtc, ExpiresToUtc = expiresToUtc, Search = search, HasProductMatch = hasProductMatch, ProductIds = productIds, Offset = offset, PageSize = pageSize }, cancellationToken)).ToList();
    }
}
