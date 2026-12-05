using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;

internal sealed class GetAvailableStockQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAvailableStockQuery, AvailableStockResponse>
{
    public async Task<Result<AvailableStockResponse>> Handle(
        GetAvailableStockQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                s.ProductId,
                s.WarehouseId,
                s.OnHandQuantity AS OnHand,
                s.ReservedQuantity AS Reserved,
                s.QuarantinedQuantity AS Quarantined,
                CASE WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
                END AS Available
            FROM [inventory].Stocks AS s
            WHERE s.IsActive = 1
              AND s.ProductId = @ProductId
              AND s.WarehouseId = @WarehouseId;
            """;

        AvailableStockResponse? row = await connection.QuerySingleOrDefaultAsync<AvailableStockResponse>(new CommandDefinition(
            sql,
            new { request.ProductId, request.WarehouseId }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<AvailableStockResponse>(StockErrors.StockNotFound)
            : row;
    }
}
