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
        var parameters = new
        {
            request.ProductId,
            request.WarehouseId
        };
        AvailableStockResponse? row = await connection.QuerySingleOrDefaultAsync<AvailableStockResponse>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<AvailableStockResponse>(StockErrors.StockNotFound);
        }
        return row;
    }
}
