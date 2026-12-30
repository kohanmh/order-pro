using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Inventory.Application.Assistant.Queries;
using OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;

namespace OrderPro.Modules.Inventory.Infrastructure.Assistant.Queries;

internal sealed class AssistantQueryRepository(IDapperQueryExecutor<InventoryQueryModule> executor) : IAssistantQueryRepository
{
    public async Task<List<AssistantIncomingItemResponse>> GetAssistantIncomingAsync(Guid? productId, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT TOP (50)
                r.[Id] AS {nameof(AssistantIncomingItemResponse.Id)},
                r.[ReceiptNumber] AS {nameof(AssistantIncomingItemResponse.ReceiptNumber)},
                r.[WarehouseId] AS {nameof(AssistantIncomingItemResponse.WarehouseId)},
                l.[ProductId] AS {nameof(AssistantIncomingItemResponse.ProductId)},
                l.[Quantity] AS {nameof(AssistantIncomingItemResponse.Quantity)},
                l.[LotNumber] AS {nameof(AssistantIncomingItemResponse.LotNumber)},
                r.[ReceivedAtUtc] AS {nameof(AssistantIncomingItemResponse.ExpectedAtUtc)}
            FROM [inventory].[PurchaseReceiptLines] AS l
            INNER JOIN [inventory].[PurchaseReceipts] AS r ON r.[Id] = l.[ReceiptId]
            WHERE r.[Status] = 'Draft'
              AND (@ProductId IS NULL OR l.[ProductId] = @ProductId)
            ORDER BY r.[ReceivedAtUtc], r.[Id];
            """;
        return (await executor.QueryAsync<AssistantIncomingItemResponse>(QueryConsistency.Eventual, "inventory.GetAssistantIncoming", sql, new { ProductId = productId }, cancellationToken)).ToList();
    }

    public Task<AssistantAvailabilityResponse> GetAssistantProductAvailabilityAsync(Guid? productId, CancellationToken cancellationToken)
    {
        string sql =
            $"""
            SELECT
                @ProductId AS {nameof(AssistantAvailabilityResponse.ProductId)},
                ISNULL(SUM(s.[OnHandQuantity]), 0) AS {nameof(AssistantAvailabilityResponse.OnHand)},
                ISNULL(SUM(s.[ReservedQuantity]), 0) AS {nameof(AssistantAvailabilityResponse.Reserved)},
                ISNULL(SUM(s.[QuarantinedQuantity]), 0) AS {nameof(AssistantAvailabilityResponse.Quarantined)},
                ISNULL(SUM(CASE WHEN s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity] < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity] END), 0)
                    AS {nameof(AssistantAvailabilityResponse.Available)},
                COUNT(*) AS {nameof(AssistantAvailabilityResponse.WarehouseCount)}
            FROM [inventory].[Stocks] AS s
            WHERE s.[ProductId] = @ProductId AND s.[IsActive] = 1;
            """;
        return executor.QuerySingleAsync<AssistantAvailabilityResponse>(QueryConsistency.Strong, "inventory.GetAssistantProductAvailability", sql, new { ProductId = productId }, cancellationToken);
    }
}
