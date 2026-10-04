using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

internal sealed class GetOrderActionQueueQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetOrderActionQueueQuery, OrderActionQueueResponse>
{
    private static readonly string[] OpenStatuses =
    [
        nameof(OrderStatus.Submitted),
        nameof(OrderStatus.Confirmed),
        nameof(OrderStatus.Shipped)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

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

        List<OrderActionQueueStatusCount> openRows =
            (await connection.QueryAsync<OrderActionQueueStatusCount>(
                new CommandDefinition(
                    openSql,
                    new { OpenStatuses },
                    cancellationToken: cancellationToken)))
            .AsList();

        var openByStatus = openRows.ToDictionary(x => x.Status, StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<OrderActionQueueStatusCount> openCounts =
        [
            CountFor(nameof(OrderStatus.Submitted)),
            CountFor(nameof(OrderStatus.Confirmed)),
            CountFor(nameof(OrderStatus.Shipped))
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
                    Cancelled = nameof(OrderStatus.Cancelled),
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
            WHERE o.Status = @Submitted
            ORDER BY o.CreatedAtUtc ASC, o.Id ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<OrderActionQueueItemResponse> attention =
            (await connection.QueryAsync<OrderActionQueueItemResponse>(
                new CommandDefinition(
                    attentionSql,
                    new { Submitted = nameof(OrderStatus.Submitted), Take = attentionLimit },
                    cancellationToken: cancellationToken)))
            .AsList();

        return new OrderActionQueueResponse(
            fromUtc,
            toUtc,
            openCounts,
            cancelledInPeriod,
            attention);

        OrderActionQueueStatusCount CountFor(string status) =>
            openByStatus.TryGetValue(status, out OrderActionQueueStatusCount? row)
                ? row
                : new OrderActionQueueStatusCount(status, 0, 0);
    }
}
