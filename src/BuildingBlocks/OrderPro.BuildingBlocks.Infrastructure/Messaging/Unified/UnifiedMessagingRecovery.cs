using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
public sealed class UnifiedMessagingRecovery<TDbContext>(
    TDbContext context, ICommandUnitOfWork unitOfWork, ModuleIdempotencyStore<TDbContext> idempotency,
    ILogger<UnifiedMessagingRecovery<TDbContext>> logger) where TDbContext : DbContext
{
    /// <summary>Applies one authorized and journaled retry cycle. Returns true only for a new state transition.</summary>
    public async Task<bool> RequeueDeadLetterAsync(Guid messageId, Guid recoveryOperationId, bool outbox, CancellationToken ct)
    {
        if (messageId == Guid.Empty || recoveryOperationId == Guid.Empty)
        {
            throw new ArgumentException("Message and authorized recovery operation identifiers are required.");
        }

        string table = outbox ? MessagingSql.Table<OutboxMessage>(context) : MessagingSql.Table<InboxMessage>(context);
        string resetConfirmationAttempts = outbox ? "ConfirmationAttemptCount=0," : "";
        var identity = new IdempotencyIdentity("messaging-recovery", "operator", recoveryOperationId.ToString("D"));
        string fingerprint = $"{(outbox ? "outbox" : "inbox")}:{messageId:D}";
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        ModuleIdempotencyStore<TDbContext>.Reservation reservation = await idempotency.ReserveAsync(identity, fingerprint, ct);
        if (reservation.Conflict || reservation.State == ModuleIdempotencyStore<TDbContext>.ReservationState.Incomplete)
        {
            throw new InvalidOperationException("The recovery operation identifier is already reserved for another or unsettled action.");
        }

        if (!reservation.IsNew)
        {
            return false;
        }

        DateTime sqlNow = await context.Database.GetDbConnection().ExecuteScalarAsync<DateTime>(
            new CommandDefinition("SELECT SYSUTCDATETIME();", transaction: transaction.GetDbTransaction(), cancellationToken: ct));
        int rows = await context.Database.GetDbConnection().ExecuteAsync(new CommandDefinition($"""
            UPDATE {table}
            SET Status=@retry, AttemptCount=0, {resetConfirmationAttempts}
                NextAttemptAtUtc=@sqlNow, LeaseId=NULL, LeaseUntilUtc=NULL, Error=NULL
            WHERE Id=@messageId AND Status=@failed;
            """, new { messageId, sqlNow, retry = outbox ? 5 : 2, failed = outbox ? 6 : 4 },
            transaction.GetDbTransaction(), cancellationToken: ct));

        // Journal the authorized decision even when a late confirmation wins the race.
        // The same operation must never independently requeue a later dead-letter cycle.
        idempotency.Complete(reservation, messageId, sqlNow);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        if (rows == 1 && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Messaging recovery {RecoveryId} requeued {MessageId} in {Module}. Outbox: {Outbox}",
                recoveryOperationId, messageId, typeof(TDbContext).Name, outbox);
        }

        return rows == 1;
    }
}
#pragma warning restore S2077
