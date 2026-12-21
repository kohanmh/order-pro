using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
public sealed class UnifiedMessagingRecovery<TDbContext>(
    TDbContext context, ILogger<UnifiedMessagingRecovery<TDbContext>> logger) where TDbContext : DbContext
{
    /// <summary>Requeues a reconciled dead-letter record. Callers must authorize and journal the recovery operation.</summary>
    public async Task<bool> RequeueDeadLetterAsync(Guid messageId, Guid recoveryOperationId, bool outbox, CancellationToken ct)
    {
        if (messageId == Guid.Empty || recoveryOperationId == Guid.Empty)
        {
            throw new ArgumentException("Message and authorized recovery operation identifiers are required.");
        }

        string table = outbox ? MessagingSql.Table<OutboxMessage>(context) : MessagingSql.Table<InboxMessage>(context);
        string resetConfirmationAttempts = outbox ? "ConfirmationAttemptCount=0," : "";
        await context.Database.OpenConnectionAsync(ct);
        try
        {
            int rows = await context.Database.GetDbConnection().ExecuteAsync(new CommandDefinition($"""
                UPDATE {table}
                SET Status=@retry, AttemptCount=0, {resetConfirmationAttempts}
                    NextAttemptAtUtc=SYSUTCDATETIME(), DeadLetteredAtUtc=NULL, LeaseId=NULL, LeaseUntilUtc=NULL, Error=NULL
                WHERE Id=@messageId AND Status=@failed;
                """, new { messageId, retry = outbox ? 5 : 2, failed = outbox ? 6 : 4 }, cancellationToken: ct));

            if (rows == 1 && logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Messaging recovery {RecoveryId} requeued {MessageId} in {Module}. Outbox: {Outbox}",
                    recoveryOperationId, messageId, typeof(TDbContext).Name, outbox);
            }

            return rows == 1;
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
#pragma warning restore S2077
