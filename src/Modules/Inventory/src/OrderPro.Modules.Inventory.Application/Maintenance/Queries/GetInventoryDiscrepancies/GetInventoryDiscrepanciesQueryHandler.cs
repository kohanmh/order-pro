using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;

internal sealed class GetInventoryDiscrepanciesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetInventoryDiscrepanciesQuery, IReadOnlyList<InventoryDiscrepancyResponse>>
{
    public async Task<Result<IReadOnlyList<InventoryDiscrepancyResponse>>> Handle(
        GetInventoryDiscrepanciesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow);
        const string sql =
            """
            WITH LotTotals AS (
                SELECT
                    ProductId,
                    WarehouseId,
                    SUM(Quantity) AS LotQuantity,
                    SUM(ReservedQuantity) AS LotReserved,
                    SUM(CASE WHEN Status <> N'Active' THEN Quantity ELSE 0 END) AS LotQuarantined,
                    SUM(CASE WHEN Status = N'Active' AND ExpiresAt IS NOT NULL AND ExpiresAt < @Today THEN 1 ELSE 0 END) AS ActiveExpiredLots
                FROM [inventory].InventoryLots
                GROUP BY ProductId, WarehouseId
            )
            SELECT
                s.Id AS StockId,
                s.ProductId,
                s.WarehouseId,
                s.OnHandQuantity AS StockQuantity,
                ISNULL(l.LotQuantity, 0) AS LotQuantity,
                s.OnHandQuantity - ISNULL(l.LotQuantity, 0) AS Difference,
                s.ReservedQuantity AS StockReserved,
                ISNULL(l.LotReserved, 0) AS LotReserved,
                s.QuarantinedQuantity AS StockQuarantined,
                ISNULL(l.LotQuarantined, 0) AS LotQuarantined,
                ISNULL(l.ActiveExpiredLots, 0) AS ActiveExpiredLots,
                CAST(NULL AS nvarchar(80)) AS Reason
            FROM [inventory].Stocks AS s
            LEFT JOIN LotTotals AS l ON l.ProductId = s.ProductId AND l.WarehouseId = s.WarehouseId
            WHERE s.OnHandQuantity <> ISNULL(l.LotQuantity, 0)
               OR s.ReservedQuantity <> ISNULL(l.LotReserved, 0)
               OR s.QuarantinedQuantity <> ISNULL(l.LotQuarantined, 0)
               OR ISNULL(l.ActiveExpiredLots, 0) > 0
            UNION ALL
            SELECT
                CAST(NULL AS uniqueidentifier) AS StockId,
                l.ProductId,
                l.WarehouseId,
                CAST(NULL AS decimal(12,2)) AS StockQuantity,
                l.LotQuantity,
                0 - l.LotQuantity AS Difference,
                CAST(NULL AS decimal(12,2)) AS StockReserved,
                l.LotReserved,
                CAST(NULL AS decimal(12,2)) AS StockQuarantined,
                l.LotQuarantined,
                l.ActiveExpiredLots,
                N'orphan_lots_without_stock' AS Reason
            FROM LotTotals AS l
            WHERE NOT EXISTS (
                SELECT 1
                FROM [inventory].Stocks AS s
                WHERE s.ProductId = l.ProductId AND s.WarehouseId = l.WarehouseId);
            """;

        List<InventoryDiscrepancyResponse> rows =
            (await connection.QueryAsync<InventoryDiscrepancyResponse>(
                new CommandDefinition(sql, new { Today = today }, cancellationToken: cancellationToken))).AsList();

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return rows;
        }

        return rows
            .Where(item =>
                (item.StockId?.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || item.ProductId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.WarehouseId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || (item.Reason?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
    }
}
