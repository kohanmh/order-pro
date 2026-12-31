using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.RetryDiscountCommitIssue;

internal sealed class RetryDiscountCommitIssueCommandHandler(
    IDiscountCommitRecoveryStore recovery,
    IEngagementReservationApi engagement) : ICommandHandler<RetryDiscountCommitIssueCommand>
{
    public async Task<Result> Handle(
        RetryDiscountCommitIssueCommand request,
        CancellationToken cancellationToken)
    {
        if (request.OutboxMessageId == Guid.Empty || request.OrderId == Guid.Empty
            || request.ReservationId == Guid.Empty)
        {
            return Result.Failure(Error.Problem(
                "Ordering.DiscountRecoveryInvalidIds", "Recovery identifiers are required"));
        }

        DiscountCommitRecoveryMessage? message = await recovery.FindDeadLetterAsync(
            request.OutboxMessageId, cancellationToken);
        if (message is null || message.OrderId != request.OrderId
            || message.ReservationId != request.ReservationId)
        {
            return Result.Failure(Error.Conflict(
                "Ordering.DiscountRecoveryScopeChanged", "Order or reservation no longer matches the outbox message"));
        }

        EngagementReservationRecoveryStatus status = await engagement.GetReservationRecoveryStatusAsync(
            request.ReservationId, request.OrderId, cancellationToken);
        if (status.State == EngagementReservationRecoveryState.Reserved)
        {
            EngagementReservationCommitResult? commit = null;
            try
            {
                commit = await engagement.CommitReservationAsync(
                    request.ReservationId, request.OrderId, cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // A lost response can follow a successful commit. Check its durable state.
            }

            status = await engagement.GetReservationRecoveryStatusAsync(
                request.ReservationId, request.OrderId, cancellationToken);
            if (status.State != EngagementReservationRecoveryState.Committed)
            {
                return commit?.IsTerminal == true
                    ? Result.Failure(Error.Conflict(
                        "Ordering.DiscountRecoveryRequiresReview", "Reservation cannot be committed; manual review is required"))
                    : Result.Failure(Error.Conflict(
                        "Ordering.DiscountRecoveryCommitPending", "Reservation commit is not confirmed; retry the same reservation later"));
            }
        }

        if (status.State != EngagementReservationRecoveryState.Committed)
        {
            return Result.Failure(Error.Conflict(
                "Ordering.DiscountRecoveryRequiresReview", $"Reservation state {status.State} requires manual review"));
        }

        bool requeued = await recovery.TryRequeueAsync(
            request.OutboxMessageId, request.OrderId, request.ReservationId, cancellationToken);
        return requeued
            ? Result.Success()
            : Result.Failure(Error.Conflict(
                "Ordering.DiscountRecoveryAlreadyHandled", "Outbox message was already handled"));
    }
}
