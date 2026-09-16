using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStock;

internal sealed class GetStockQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetStockQuery, StockAdminResponse>
{
    public async Task<Result<StockAdminResponse>> Handle(
        GetStockQuery request,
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
            WHERE s.Id = @StockId;
            """;

        GetStocksQueryHandler.StockRow? row = await connection.QuerySingleOrDefaultAsync<GetStocksQueryHandler.StockRow>(
            sql,
            new { request.StockId });

        return row is null
            ? Result.Failure<StockAdminResponse>(StockErrors.NotFound(request.StockId))
            : GetStocksQueryHandler.Map(row);
    }
}
