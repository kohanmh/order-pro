using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues;

internal sealed class GetDiscountCommitIssuesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IEngagementApi engagement)
    : IQueryHandler<GetDiscountCommitIssuesQuery, IReadOnlyList<DiscountCommitIssueResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountCommitIssueResponse>>> Handle(
        GetDiscountCommitIssuesQuery request,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (@Limit)
                o.Id AS OrderId,
                o.DiscountReservationId AS ReservationId,
                m.Id AS OutboxMessageId,
                m.AttemptCount,
                m.LastAttemptAtUtc,
                m.NextAttemptAtUtc,
                m.DeadLetteredAtUtc
            FROM [ordering].OutboxMessages AS m
            INNER JOIN [ordering].Orders AS o
                ON o.Id = TRY_CONVERT(uniqueidentifier, JSON_VALUE(m.Content, '$.OrderId'))
            WHERE m.ProcessedOnUtc IS NULL
              AND m.Type = 'OrderSubmittedDomainEvent'
              AND o.DiscountReservationId IS NOT NULL
            ORDER BY m.OccurredOnUtc DESC, m.Id DESC;
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<CommitIssueRow> rows = (await connection.QueryAsync<CommitIssueRow>(
            new CommandDefinition(sql, new { Limit = Math.Clamp(request.Limit, 1, 100) },
                cancellationToken: cancellationToken))).AsList();
        var issues = new List<DiscountCommitIssueResponse>(rows.Count);
        foreach (CommitIssueRow row in rows)
        {
            bool committed = await engagement.IsReservationCommittedAsync(
                row.ReservationId, row.OrderId, cancellationToken);
            string state = committed ? "DeliveryRetrying" : "CommitRetrying";
            if (row.DeadLetteredAtUtc is not null)
            {
                state = "NeedsManualReview";
            }

            issues.Add(new DiscountCommitIssueResponse(
                row.OrderId,
                row.ReservationId,
                row.OutboxMessageId,
                row.AttemptCount,
                row.LastAttemptAtUtc,
                row.NextAttemptAtUtc,
                row.DeadLetteredAtUtc,
                committed,
                state));
        }

        return issues;
    }

    private sealed record CommitIssueRow(
        Guid OrderId,
        Guid ReservationId,
        Guid OutboxMessageId,
        int AttemptCount,
        DateTime? LastAttemptAtUtc,
        DateTime? NextAttemptAtUtc,
        DateTime? DeadLetteredAtUtc);
}
