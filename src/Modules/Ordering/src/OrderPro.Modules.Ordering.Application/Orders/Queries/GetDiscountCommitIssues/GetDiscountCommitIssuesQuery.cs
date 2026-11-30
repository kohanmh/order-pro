using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues;

public sealed record GetDiscountCommitIssuesQuery(int Limit)
    : IQuery<IReadOnlyList<DiscountCommitIssueResponse>>;

public sealed record DiscountCommitIssueResponse(
    Guid OrderId,
    Guid ReservationId,
    Guid OutboxMessageId,
    int AttemptCount,
    DateTime? LastAttemptAtUtc,
    DateTime? NextAttemptAtUtc,
    DateTime? DeadLetteredAtUtc,
    bool ReservationCommitted,
    string State,
    string ReservationState,
    string FailureReason,
    string NextAction);
