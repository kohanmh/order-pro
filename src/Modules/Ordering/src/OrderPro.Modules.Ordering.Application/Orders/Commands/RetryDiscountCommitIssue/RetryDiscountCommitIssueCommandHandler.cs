using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.RetryDiscountCommitIssue;

internal sealed class RetryDiscountCommitIssueCommandHandler(
    IDbConnectionFactory dbConnectionFactory,
    IEngagementApi engagement) : ICommandHandler<RetryDiscountCommitIssueCommand>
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

        const string lookupSql =
            """
            SELECT o.Id AS OrderId, o.DiscountReservationId AS ReservationId
            FROM [ordering].OutboxMessages AS m
            INNER JOIN [ordering].Orders AS o
                ON o.Id = TRY_CONVERT(uniqueidentifier, JSON_VALUE(m.Content, '$.OrderId'))
            WHERE m.Id = @OutboxMessageId
              AND m.ProcessedOnUtc IS NULL
              AND m.DeadLetteredAtUtc IS NOT NULL
              AND m.Type = 'OrderSubmittedDomainEvent';
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        RecoveryRow? row = await connection.QuerySingleOrDefaultAsync<RecoveryRow>(
            new CommandDefinition(lookupSql, new { request.OutboxMessageId },
                cancellationToken: cancellationToken));
        if (row is null || row.OrderId != request.OrderId
            || row.ReservationId != request.ReservationId)
        {
            return Result.Failure(Error.Conflict(
                "Ordering.DiscountRecoveryScopeChanged", "Order or reservation no longer matches the outbox message"));
        }

        if (!await engagement.IsReservationCommittedAsync(
                request.ReservationId, request.OrderId, cancellationToken))
        {
            return Result.Failure(Error.Conflict(
                "Ordering.DiscountRecoveryRequiresReview", "Reservation must be committed before retrying order delivery"));
        }

        const string retrySql =
            """
            UPDATE m
            SET DeadLetteredAtUtc = NULL,
                NextAttemptAtUtc = NULL,
                AttemptCount = 0,
                Error = NULL
            FROM [ordering].OutboxMessages AS m
            INNER JOIN [ordering].Orders AS o
                ON o.Id = TRY_CONVERT(uniqueidentifier, JSON_VALUE(m.Content, '$.OrderId'))
            WHERE m.Id = @OutboxMessageId
              AND o.Id = @OrderId
              AND o.DiscountReservationId = @ReservationId
              AND m.ProcessedOnUtc IS NULL
              AND m.DeadLetteredAtUtc IS NOT NULL
              AND m.Type = 'OrderSubmittedDomainEvent';
            """;
        int updated = await connection.ExecuteAsync(new CommandDefinition(
            retrySql, new { request.OutboxMessageId, request.OrderId, request.ReservationId },
            cancellationToken: cancellationToken));
        return updated == 1
            ? Result.Success()
            : Result.Failure(Error.Conflict(
                "Ordering.DiscountRecoveryAlreadyHandled", "Outbox message was already handled"));
    }

    private sealed record RecoveryRow(Guid OrderId, Guid? ReservationId);
}
