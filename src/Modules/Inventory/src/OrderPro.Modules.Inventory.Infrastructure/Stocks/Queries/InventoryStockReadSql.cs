namespace OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

internal static class InventoryStockReadSql
{
    internal const string Select =
        """
        SELECT
            s.Id,
            s.ProductId,
            s.WarehouseId,
            w.Name AS WarehouseName,
            s.OnHandQuantity AS OnHand,
            s.ReservedQuantity AS Reserved,
            s.DistributorReservedQuantity AS DistributorReserved,
            s.ReservedQuantity - s.DistributorReservedQuantity AS OtherReserved,
            s.QuarantinedQuantity AS Quarantined,
            CASE WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                THEN CAST(0 AS decimal(12,2))
                ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
            END AS Available,
            CASE WHEN s.ReservedQuantity > s.OnHandQuantity
                THEN s.ReservedQuantity - s.OnHandQuantity
                ELSE CAST(0 AS decimal(12,2))
            END AS Shortage,
            sync.LastSuccessfulSyncAtUtc,
            w.VendorBranchId,
            CASE WHEN sync.LastSuccessfulSyncAtUtc IS NULL THEN N'pending' ELSE N'synced' END AS SyncStatus,
            s.IsActive,
            s.RowVersion
        FROM [inventory].Stocks AS s
        INNER JOIN [inventory].Warehouses AS w ON w.Id = s.WarehouseId
        LEFT JOIN [inventory].DistributorStockSyncState AS sync ON sync.VendorBranchId = w.VendorBranchId
        """;
}
