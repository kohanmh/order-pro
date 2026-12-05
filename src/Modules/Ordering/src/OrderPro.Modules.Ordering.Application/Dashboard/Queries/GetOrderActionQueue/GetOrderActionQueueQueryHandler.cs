using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

internal sealed class GetOrderActionQueueQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetOrderActionQueueQuery, OrderActionQueueResponse>
{
    private static readonly int[] OpenStatuses =
    [
        (int)OrderStatus.Pending,
        (int)OrderStatus.Approved,
        (int)OrderStatus.Shipped
    ];

    public async Task<Result<OrderActionQueueResponse>> Handle(
        GetOrderActionQueueQuery request,
        CancellationToken cancellationToken)
    {
        int attentionLimit = request.AttentionLimit switch
        {
            < 1 => 5,
            > 20 => 20,
            _ => request.AttentionLimit
        };

        DateTime toUtc = request.ToUtc ?? dateTimeProvider.UtcNow;
        DateTime fromUtc = request.FromUtc ?? toUtc.AddDays(-7);
        if (fromUtc > toUtc)
        {
            (fromUtc, toUtc) = (toUtc, fromUtc);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string openSql =
            """
            SELECT
                o.Status,
                COUNT(*) AS Count,
                ISNULL(SUM(o.TotalMinorUnits), 0) AS TotalMinorUnits
            FROM [ordering].Orders AS o
            WHERE o.Status IN @OpenStatuses
            GROUP BY o.Status;
            """;

        List<StatusCountRow> openRows =
            (await connection.QueryAsync<StatusCountRow>(
                new CommandDefinition(
                    openSql,
                    new { OpenStatuses },
                    cancellationToken: cancellationToken)))
            .AsList();

        var openByStatus = openRows.ToDictionary(x => x.Status);
        IReadOnlyList<OrderActionQueueStatusCount> openCounts =
        [
            CountFor(OrderStatus.Pending),
            CountFor(OrderStatus.Approved),
            CountFor(OrderStatus.Shipped)
        ];

        const string cancelledSql =
            """
            SELECT COUNT(*)
            FROM [ordering].Orders AS o
            WHERE o.Status = @Cancelled
              AND o.CreatedAtUtc >= @FromUtc
              AND o.CreatedAtUtc < @ToUtc;
            """;

        int cancelledInPeriod = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                cancelledSql,
                new
                {
                    Cancelled = (int)OrderStatus.Cancelled,
                    FromUtc = fromUtc,
                    ToUtc = toUtc
                },
                cancellationToken: cancellationToken));

        const string attentionSql =
            """
            SELECT
                o.Id,
                o.CustomerNameSnapshot AS Customer,
                o.StoreNameSnapshot AS Store,
                o.Status,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc
            FROM [ordering].Orders AS o
            WHERE o.Status = @Pending
            ORDER BY o.CreatedAtUtc ASC, o.Id ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<AttentionRow> attentionRows =
            (await connection.QueryAsync<AttentionRow>(
                new CommandDefinition(
                    attentionSql,
                    new { Pending = (int)OrderStatus.Pending, Take = attentionLimit },
                    cancellationToken: cancellationToken)))
            .AsList();

        List<OrderActionQueueItemResponse> attention =
        [
            .. attentionRows.Select(row => new OrderActionQueueItemResponse(
                row.Id,
                row.Customer,
                row.Store,
                OrderStatusParser.ToWire(row.Status),
                row.TotalMinorUnits,
                row.Currency,
                row.CreatedAtUtc))
        ];

        return new OrderActionQueueResponse(
            fromUtc,
            toUtc,
            openCounts,
            cancelledInPeriod,
            attention);

        OrderActionQueueStatusCount CountFor(OrderStatus status)
        {
            int key = (int)status;
            return openByStatus.TryGetValue(key, out StatusCountRow? row)
                ? new OrderActionQueueStatusCount(OrderStatusParser.ToWire(status), row.Count, row.TotalMinorUnits)
                : new OrderActionQueueStatusCount(OrderStatusParser.ToWire(status), 0, 0);
        }
    }

    private sealed record StatusCountRow(int Status, int Count, long TotalMinorUnits);

    private sealed record AttentionRow(
        Guid Id,
        string Customer,
        string Store,
        int Status,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc);
}
