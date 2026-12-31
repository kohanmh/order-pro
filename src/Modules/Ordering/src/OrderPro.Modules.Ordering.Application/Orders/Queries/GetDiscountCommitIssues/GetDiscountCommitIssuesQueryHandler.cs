using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues;

internal sealed class GetDiscountCommitIssuesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IEngagementReservationApi engagement)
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
                m.DeadLetteredAtUtc,
                m.Error AS ErrorText
            FROM [ordering].OutboxMessages AS m
            INNER JOIN [ordering].Orders AS o
                ON o.Id = TRY_CONVERT(uniqueidentifier, JSON_VALUE(m.Content, '$.OrderId'))
            WHERE m.ProcessedOnUtc IS NULL
              AND m.Type = 'OrderSubmittedDomainEvent'
              AND o.DiscountReservationId IS NOT NULL
            ORDER BY m.OccurredOnUtc DESC, m.Id DESC;
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<CommitIssueRow> rows = (await connection.QueryAsync<CommitIssueRow>(
            new CommandDefinition(sql, new { Limit = Math.Clamp(request.Limit, 1, 100) },
                cancellationToken: cancellationToken))).AsList();
        var issues = new List<DiscountCommitIssueResponse>(rows.Count);
        foreach (CommitIssueRow row in rows)
        {
            EngagementReservationRecoveryStatus reservation = await engagement.GetReservationRecoveryStatusAsync(
                row.ReservationId, row.OrderId, cancellationToken);
            bool committed = reservation.State == EngagementReservationRecoveryState.Committed;
            bool valid = committed || reservation.State == EngagementReservationRecoveryState.Reserved;
            string state;
            string nextAction;
            if (!valid)
            {
                state = "NeedsManualReview";
                nextAction = "ManualReview";
            }
            else if (row.DeadLetteredAtUtc is null)
            {
                state = committed ? "DeliveryRetrying" : "CommitRetrying";
                nextAction = "WaitForOutbox";
            }
            else
            {
                state = "NeedsManualReview";
                nextAction = committed ? "RetryDelivery" : "RetryCommit";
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
                state,
                reservation.State.ToString(),
                FailureReason(row.ErrorText),
                nextAction));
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
        DateTime? DeadLetteredAtUtc,
        string? ErrorText)
    {
        public CommitIssueRow() : this(Guid.Empty, Guid.Empty, Guid.Empty, 0, null, null, null, null)
        {
        }
    }

    private static string FailureReason(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return "None";
        }

        const string marker = "Discount reservation commit failed: ";
        int start = error.IndexOf(marker, StringComparison.Ordinal);
        if (start >= 0)
        {
            ReadOnlySpan<char> code = error.AsSpan(start + marker.Length);
            int length = 0;
            while (length < code.Length && length < 100
                   && (char.IsAsciiLetterOrDigit(code[length]) || code[length] is '.' or '_' or '-'))
            {
                length++;
            }

            return length > 0 ? $"DiscountCommit:{code[..length].ToString()}" : "DiscountCommitFailed";
        }

        return error.Contains("TimeoutException", StringComparison.Ordinal)
            ? "TimeoutOrUnknownOutcome"
            : "DeliveryOrCommitFailed";
    }
}
