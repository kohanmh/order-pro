using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;

internal sealed class GetBulkAvailableStockQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetBulkAvailableStockQuery, IReadOnlyList<AvailableStockResponse>>
{
    public async Task<Result<IReadOnlyList<AvailableStockResponse>>> Handle(
        GetBulkAvailableStockQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Items.Count is 0 or > 200)
        {
            return Result.Failure<IReadOnlyList<AvailableStockResponse>>(StockErrors.InvalidOperation);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var output = new List<AvailableStockResponse>();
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
            WHERE s.ProductId = @ProductId AND s.WarehouseId = @WarehouseId;
            """;

        foreach (BulkAvailableStockItem item in request.Items)
        {
            AvailableStockResponse? row = await connection.QuerySingleOrDefaultAsync<AvailableStockResponse>(new CommandDefinition(
                sql,
                new { item.ProductId, item.WarehouseId }, cancellationToken: cancellationToken));
            if (row is not null)
            {
                output.Add(row);
            }
        }

        return output;
    }
}
