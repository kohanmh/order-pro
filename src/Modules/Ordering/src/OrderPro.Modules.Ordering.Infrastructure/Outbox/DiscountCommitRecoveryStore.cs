using System.Data.Common;
using Dapper;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

internal sealed class DiscountCommitRecoveryStore(OrderingDbContext context)
    : IDiscountCommitRecoveryStore
{
    public async Task<DiscountCommitRecoveryMessage?> FindDeadLetterAsync(
        Guid outboxMessageId,
        CancellationToken cancellationToken)
    {
        const string sql =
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

        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            DbConnection connection = context.Database.GetDbConnection();
            return await connection.QuerySingleOrDefaultAsync<DiscountCommitRecoveryMessage>(
                new CommandDefinition(sql, new { OutboxMessageId = outboxMessageId },
                    cancellationToken: cancellationToken));
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    public async Task<bool> TryRequeueAsync(
        Guid outboxMessageId,
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        const string sql =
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

        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            DbConnection connection = context.Database.GetDbConnection();
            int updated = await connection.ExecuteAsync(new CommandDefinition(
                sql, new { OutboxMessageId = outboxMessageId, OrderId = orderId, ReservationId = reservationId },
                cancellationToken: cancellationToken));
            return updated == 1;
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
