using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

public sealed record AssistantAvailabilityResponse(
    Guid ProductId,
    decimal OnHand,
    decimal Reserved,
    decimal Quarantined,
    decimal Available,
    int WarehouseCount);

public sealed record GetAssistantProductAvailabilityQuery(Guid ProductId) : IQuery<AssistantAvailabilityResponse>;

internal sealed class GetAssistantProductAvailabilityQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAssistantProductAvailabilityQuery, AssistantAvailabilityResponse>
{
    public async Task<Result<AssistantAvailabilityResponse>> Handle(
        GetAssistantProductAvailabilityQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                @ProductId AS ProductId,
                ISNULL(SUM(s.OnHandQuantity), 0) AS OnHand,
                ISNULL(SUM(s.ReservedQuantity), 0) AS Reserved,
                ISNULL(SUM(s.QuarantinedQuantity), 0) AS Quarantined,
                ISNULL(SUM(CASE WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                    THEN CAST(0 AS decimal(12,2))
                    ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity END), 0) AS Available,
                COUNT(*) AS WarehouseCount
            FROM [inventory].Stocks AS s
            WHERE s.ProductId = @ProductId AND s.[IsActive] = 1;
            """;

        AssistantAvailabilityResponse row = await connection.QuerySingleAsync<AssistantAvailabilityResponse>(new CommandDefinition(
            sql,
            new { request.ProductId }, cancellationToken: cancellationToken));

        return row;
    }
}

public sealed record AssistantIncomingItemResponse(
    Guid Id,
    string ReceiptNumber,
    Guid WarehouseId,
    Guid ProductId,
    decimal Quantity,
    string LotNumber,
    DateTime ExpectedAtUtc);

public sealed record AssistantIncomingResponse(
    IReadOnlyList<AssistantIncomingItemResponse> Items,
    DateTime AsOfUtc);

public sealed record GetAssistantIncomingQuery(Guid? ProductId) : IQuery<AssistantIncomingResponse>;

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
        const string sql =
            """
            SELECT TOP (50)
                r.Id, r.ReceiptNumber, r.WarehouseId, l.ProductId, l.Quantity, l.LotNumber,
                r.ReceivedAtUtc AS ExpectedAtUtc
            FROM [inventory].PurchaseReceiptLines AS l
            INNER JOIN [inventory].PurchaseReceipts AS r ON r.Id = l.ReceiptId
            WHERE r.Status = 'Draft'
              AND (@ProductId IS NULL OR l.ProductId = @ProductId)
            ORDER BY r.ReceivedAtUtc, r.Id;
            """;

        List<AssistantIncomingItemResponse> items =
            (await connection.QueryAsync<AssistantIncomingItemResponse>(new CommandDefinition(sql, new { request.ProductId }, cancellationToken: cancellationToken))).AsList();

        return new AssistantIncomingResponse(items, clock.UtcNow);
    }
}
