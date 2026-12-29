using System.Text.Json;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;

internal sealed class GetBulkAvailableStockQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetBulkAvailableStockQuery, IReadOnlyList<AvailableStockResponse>>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<Result<IReadOnlyList<AvailableStockResponse>>> Handle(
        GetBulkAvailableStockQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Items.Count is 0 || request.Items.Count > SellableStockSql.MaxBulkPairs)
        {
            return Result.Failure<IReadOnlyList<AvailableStockResponse>>(StockErrors.InvalidOperation);
        }

        var payload = new BulkPair[request.Items.Count];
        for (int index = 0; index < request.Items.Count; index++)
        {
            BulkAvailableStockItem item = request.Items[index];
            if (item.ProductId == Guid.Empty || item.WarehouseId == Guid.Empty)
            {
                return Result.Failure<IReadOnlyList<AvailableStockResponse>>(StockErrors.IdentifiersRequired);
            }

            payload[index] = new BulkPair(index, item.ProductId, item.WarehouseId);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
            $"""
            SELECT
                req.[ProductId] AS {nameof(AvailableStockResponse.ProductId)},
                req.[WarehouseId] AS {nameof(AvailableStockResponse.WarehouseId)},
                ISNULL(s.[OnHandQuantity], 0) AS {nameof(AvailableStockResponse.OnHand)},
                ISNULL(s.[ReservedQuantity], 0) AS {nameof(AvailableStockResponse.Reserved)},
                ISNULL(s.[QuarantinedQuantity], 0) AS {nameof(AvailableStockResponse.Quarantined)},
                CASE WHEN s.[ProductId] IS NULL THEN CAST(0 AS decimal(12,2))
                     ELSE {SellableStockSql.RowAvailableS}
                END AS {nameof(AvailableStockResponse.Available)},
                CASE WHEN s.[ProductId] IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END
                    AS {nameof(AvailableStockResponse.Found)}
            FROM OPENJSON(@Items) WITH (
                [Ordinal] int '$.ordinal',
                [ProductId] uniqueidentifier '$.productId',
                [WarehouseId] uniqueidentifier '$.warehouseId'
            ) AS req
            LEFT JOIN [inventory].[Stocks] AS s
                ON s.[ProductId] = req.[ProductId]
               AND s.[WarehouseId] = req.[WarehouseId]
               AND s.[IsActive] = 1
            ORDER BY req.[Ordinal];
            """;

        IEnumerable<AvailableStockResponse> rows = await connection.QueryAsync<AvailableStockResponse>(
            new CommandDefinition(
                sql,
                new { Items = JsonSerializer.Serialize(payload, JsonOptions) },
                cancellationToken: cancellationToken));

        return rows.AsList();
    }

    private sealed record BulkPair(int Ordinal, Guid ProductId, Guid WarehouseId);
}
