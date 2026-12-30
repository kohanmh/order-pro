using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Inventory.Infrastructure.PublicApi;

internal sealed class StoreSellableInventoryApi(IDbConnectionFactory dbConnectionFactory) : IStoreSellableInventoryApi
{
    public async Task<Result<IReadOnlyList<SellableInventoryItemResult>>> GetSellableAsync(
        SellableInventoryRequest request,
        CancellationToken cancellationToken = default)
    {
        SellableInventoryItemRequest[] items =
        [
            .. request.Items
                .Where(item => item.ProductId != Guid.Empty && item.VendorBranchId != Guid.Empty)
                .GroupBy(item => (item.ProductId, item.VendorBranchId))
                .Select(group => group.First())
        ];

        if (items.Length == 0)
        {
            return Result.Success<IReadOnlyList<SellableInventoryItemResult>>([]);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var results = new List<SellableInventoryItemResult>(items.Length);

        foreach (SellableInventoryItemRequest[] batch in items.Chunk(SellableStockSql.MaxBulkPairs))
        {
            string json = System.Text.Json.JsonSerializer.Serialize(
                batch.Select(item => new { productId = item.ProductId, vendorBranchId = item.VendorBranchId }));

#pragma warning disable S2077
            string sql =
                $"""
                WITH pairs AS
                (
                    SELECT productId, vendorBranchId
                    FROM OPENJSON(@PairsJson)
                    WITH
                    (
                        productId uniqueidentifier '$.productId',
                        vendorBranchId uniqueidentifier '$.vendorBranchId'
                    )
                ),
                warehouses AS
                (
                    SELECT w.VendorBranchId, w.Id AS WarehouseId, COUNT(*) OVER (PARTITION BY w.VendorBranchId) AS WarehouseCount
                    FROM inventory.Warehouses AS w
                    INNER JOIN (SELECT DISTINCT vendorBranchId FROM pairs) AS b
                        ON b.vendorBranchId = w.VendorBranchId
                    WHERE w.IsActive = 1
                      AND w.IsDistributorManaged = 1
                )
                SELECT
                    p.productId AS ProductId,
                    p.vendorBranchId AS VendorBranchId,
                    w.WarehouseId,
                    s.Id AS StockId,
                    CASE
                        WHEN w.WarehouseId IS NULL THEN CAST(0 AS decimal(12,2))
                        WHEN w.WarehouseCount <> 1 THEN CAST(0 AS decimal(12,2))
                        WHEN s.Id IS NULL THEN CAST(0 AS decimal(12,2))
                        ELSE {SellableStockSql.RowAvailableS}
                    END AS AvailableQuantity,
                    CASE
                        WHEN w.WarehouseCount = 1 AND s.Id IS NOT NULL AND ({SellableStockSql.RowAvailableS}) > 0 THEN CAST(1 AS bit)
                        ELSE CAST(0 AS bit)
                    END AS IsOrderable,
                    CASE
                        WHEN w.WarehouseId IS NULL THEN N'InvalidWarehouse'
                        WHEN w.WarehouseCount <> 1 THEN N'InvalidWarehouse'
                        WHEN s.Id IS NULL THEN N'StockNotFound'
                        WHEN ({SellableStockSql.RowAvailableS}) <= 0 THEN N'InsufficientStock'
                        ELSE NULL
                    END AS ReasonCode
                FROM pairs AS p
                LEFT JOIN warehouses AS w ON w.VendorBranchId = p.vendorBranchId AND w.WarehouseCount = 1
                LEFT JOIN inventory.Stocks AS s
                    ON s.WarehouseId = w.WarehouseId
                   AND s.ProductId = p.productId
                   AND s.IsActive = 1;
                """;
#pragma warning restore S2077

            IEnumerable<SellableRow> rows = await connection.QueryAsync<SellableRow>(
                new CommandDefinition(sql, new { PairsJson = json }, cancellationToken: cancellationToken));

            foreach (SellableRow row in rows)
            {
                results.Add(new SellableInventoryItemResult(
                    row.ProductId,
                    row.VendorBranchId,
                    row.WarehouseId ?? Guid.Empty,
                    row.StockId ?? Guid.Empty,
                    row.AvailableQuantity,
                    row.IsOrderable,
                    row.ReasonCode));
            }
        }

        return results;
    }

#pragma warning disable S3459
    private sealed class SellableRow
    {
        public Guid ProductId { get; set; }
        public Guid VendorBranchId { get; set; }
        public Guid? WarehouseId { get; set; }
        public Guid? StockId { get; set; }
        public decimal AvailableQuantity { get; set; }
        public bool IsOrderable { get; set; }
        public string? ReasonCode { get; set; }
    }
#pragma warning restore S3459
}
