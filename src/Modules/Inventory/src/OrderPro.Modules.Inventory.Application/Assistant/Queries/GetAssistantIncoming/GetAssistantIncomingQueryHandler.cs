namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantIncoming;

internal sealed class GetAssistantIncomingQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetAssistantIncomingQuery, AssistantIncomingResponse>
{
    public async Task<Result<AssistantIncomingResponse>> Handle(
        GetAssistantIncomingQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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

        List<AssistantIncomingItemResponse> items =
            (await connection.QueryAsync<AssistantIncomingItemResponse>(new CommandDefinition(
                sql,
                new { request.ProductId },
                cancellationToken: cancellationToken))).AsList();

        return new AssistantIncomingResponse(items, clock.UtcNow);
    }
}
