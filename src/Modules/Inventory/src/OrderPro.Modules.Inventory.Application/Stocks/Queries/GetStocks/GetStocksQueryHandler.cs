using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

internal sealed class GetStocksQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStocksQuery, IReadOnlyList<StockAdminResponse>>
{
    public async Task<Result<IReadOnlyList<StockAdminResponse>>> Handle(
        GetStocksQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                s.Id,
                s.ProductId,
                s.WarehouseId,
                s.OnHandQuantity AS OnHand,
                s.ReservedQuantity AS Reserved,
                s.QuarantinedQuantity AS Quarantined,
                CASE WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                END AS Available,
                s.IsActive,
                s.RowVersion
            FROM [inventory].Stocks AS s
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
            ORDER BY s.WarehouseId, s.ProductId;
            """;

        List<StockRow> rows = (await connection.QueryAsync<StockRow>(sql, new
        {
            request.WarehouseId,
            request.ProductId
        })).AsList();

        return rows.Select(Map).ToList();
    }

    internal static StockAdminResponse Map(StockRow row) =>
        new(
            row.Id,
            row.ProductId,
            row.WarehouseId,
            row.OnHand,
            row.Reserved,
            row.Quarantined,
            row.Available,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion));

    internal sealed record StockRow(
        Guid Id,
        Guid ProductId,
        Guid WarehouseId,
        decimal OnHand,
        decimal Reserved,
        decimal Quarantined,
        decimal Available,
        bool IsActive,
        byte[] RowVersion);
}
