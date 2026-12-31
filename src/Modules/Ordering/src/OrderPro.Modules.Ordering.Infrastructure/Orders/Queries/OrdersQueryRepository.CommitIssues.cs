using OrderPro.BuildingBlocks.Application.Data;
using CommitIssueRow = OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues.GetDiscountCommitIssuesQueryHandler.CommitIssueRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository
{
    public Task<IReadOnlyList<CommitIssueRow>> GetDiscountCommitIssuesAsync(int limit, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@Limit)
                o.Id AS OrderId,
                o.DiscountReservationId AS ReservationId,
                m.Id AS OutboxMessageId,
                m.AttemptCount,
                m.LastAttemptAtUtc,
                m.NextAttemptAtUtc,
                m.DeadLetteredAtUtc,
                m.Error AS ErrorText
            FROM [ordering].OutboxMessages AS m
            INNER JOIN [ordering].Orders AS o
                ON o.Id = TRY_CONVERT(uniqueidentifier, COALESCE(JSON_VALUE(CASE WHEN ISJSON(m.Content) = 1 THEN m.Content ELSE N'{}' END, '$.orderId'), JSON_VALUE(CASE WHEN ISJSON(m.Content) = 1 THEN m.Content ELSE N'{}' END, '$.OrderId')))
            WHERE m.ProcessedOnUtc IS NULL
              AND m.EventKind = 0 AND m.Status IN (0,5,6) AND m.Type = 'OrderPro.Modules.Ordering.Domain.Orders.Events.OrderSubmittedDomainEvent'
              AND o.DiscountReservationId IS NOT NULL
            ORDER BY m.OccurredOnUtc DESC, m.Id DESC;
            """;
        return executor.QueryAsync<CommitIssueRow>(QueryConsistency.Strong, "ordering.orders.discount-commit-issues", sql, new { Limit = limit }, cancellationToken);
    }
}
