namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

internal sealed class GetAssistantProductAvailabilityQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAssistantProductAvailabilityQuery, AssistantAvailabilityResponse>
{
    public async Task<Result<AssistantAvailabilityResponse>> Handle(
        GetAssistantProductAvailabilityQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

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

        AssistantAvailabilityResponse row = await connection.QuerySingleAsync<AssistantAvailabilityResponse>(
            new CommandDefinition(sql, new { request.ProductId }, cancellationToken: cancellationToken));

        return row;
    }
}
