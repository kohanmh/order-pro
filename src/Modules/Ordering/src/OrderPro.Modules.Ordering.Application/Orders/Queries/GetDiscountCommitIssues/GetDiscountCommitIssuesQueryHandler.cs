using OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues;

internal sealed class GetDiscountCommitIssuesQueryHandler(
    IOrdersQueryRepository repository,
    IEngagementReservationApi engagement)
    : IQueryHandler<GetDiscountCommitIssuesQuery, IReadOnlyList<DiscountCommitIssueResponse>>
{
    public async Task<Result<IReadOnlyList<DiscountCommitIssueResponse>>> Handle(
        GetDiscountCommitIssuesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CommitIssueRow> rows = await repository.GetDiscountCommitIssuesAsync(Math.Clamp(request.Limit, 1, 100), cancellationToken);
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

    internal sealed record CommitIssueRow(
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
