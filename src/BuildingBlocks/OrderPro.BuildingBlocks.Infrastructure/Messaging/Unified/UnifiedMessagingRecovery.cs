using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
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
    /// <summary>Reads a dead-lettered domain event without exposing a mutable message entity.</summary>
    public async Task<TEvent?> FindDeadLetterDomainEventAsync<TEvent>(Guid id, CancellationToken ct)
        where TEvent : class, IDomainEvent
    {
        string? payload = await context.Set<OutboxMessage>().AsNoTracking()
            .Where(x => x.Id == id && x.EventKind == EventKind.Domain
                && x.Status == OutboxStatus.DeadLetter && x.Type == typeof(TEvent).FullName
                && x.ProcessedOnUtc == null)
            .Select(x => x.Content).SingleOrDefaultAsync(ct);
        return payload is null ? null : DeserializeDomain<TEvent>(payload, id);
    }

    /// <summary>Requeues a business-authorized domain recovery, preserving the original event and claim identity.</summary>
    public async Task<bool> TryRequeueDomainEventAsync<TEvent>(
        Guid id, Func<TEvent, CancellationToken, Task<bool>> validateOwnedResource, CancellationToken ct)
        where TEvent : class, IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(validateOwnedResource);
        string table = MessagingSql.Table<OutboxMessage>(context);
        await using IDbContextTransaction tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        System.Data.Common.DbConnection connection = context.Database.GetDbConnection();
        string? payload = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition($"""
            SELECT Content FROM {table} WITH (UPDLOCK, HOLDLOCK)
            WHERE Id=@id AND EventKind=0 AND Status=6 AND Type=@type AND ProcessedOnUtc IS NULL;
            """, new { id, type = typeof(TEvent).FullName }, tx.GetDbTransaction(), cancellationToken: ct));
        if (payload is null || !await validateOwnedResource(DeserializeDomain<TEvent>(payload, id), ct))
        {
            return false;
        }

        int rows = await connection.ExecuteAsync(new CommandDefinition($"""
            UPDATE {table}
            SET Status=5, AttemptCount=0, NextAttemptAtUtc=NULL, DeadLetteredAtUtc=NULL,
                LeaseId=NULL, LeaseUntilUtc=NULL, Error=NULL
            WHERE Id=@id AND EventKind=0 AND Status=6 AND Type=@type AND ProcessedOnUtc IS NULL;
            """, new { id, type = typeof(TEvent).FullName }, tx.GetDbTransaction(), cancellationToken: ct));
        await tx.CommitAsync(ct);
        return rows == 1;
    }

    private static TEvent DeserializeDomain<TEvent>(string payload, Guid id) where TEvent : class, IDomainEvent
    {
        TEvent value = JsonSerializer.Deserialize<TEvent>(payload, ModuleOutboxContracts.Serializer)
            ?? throw new InvalidOperationException("The stored domain recovery event is invalid.");
        if (value.Id != id)
        {
            throw new InvalidOperationException("The stored domain recovery event has a different identity.");
        }
        return value;
    }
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
