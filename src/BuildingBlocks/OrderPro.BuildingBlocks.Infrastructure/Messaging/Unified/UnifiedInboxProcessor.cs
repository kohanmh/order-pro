using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
internal sealed class UnifiedInboxProcessor<TDbContext, TUnitOfWork>(
    TDbContext db, IServiceProvider services, ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork> transactions,
    ModuleMessagingRoutes routes, ModuleMessagingOptions settings, ILogger<UnifiedInboxProcessor<TDbContext, TUnitOfWork>> logger)
    where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
{
    internal async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        string table = MessagingSql.Table<InboxMessage>(db);
        string claimHead = MessagingSql.FairClaim(table, """
            Status IN (0,1,2) AND AttemptCount < @MaxAttempts AND (LeaseUntilUtc IS NULL OR LeaseUntilUtc <= SYSUTCDATETIME())
            """);
        int processed = 0;
        for (; processed < settings.Delivery.BatchSize; processed++)
        {
            long claimStarted = Stopwatch.GetTimestamp();
            var lease = Guid.NewGuid();
            InboxWork? claim;
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                claim = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<InboxWork>(new CommandDefinition($"""
                    -- A pooled session can retain Serializable from Inbox work. READPAST requires Read Committed here.
                    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

                    {claimHead}
                    UPDATE delivery SET Status=1, LeaseId=@lease,
                        LeaseUntilUtc=DATEADD(second,@LeaseSeconds,SYSUTCDATETIME()),
                        LastAttemptAtUtc=SYSUTCDATETIME(), AttemptCount=AttemptCount+1
                    OUTPUT inserted.Id, inserted.MessageId, inserted.Content, inserted.Type, inserted.ContractVersion,
                        inserted.HandlerKey, inserted.EventId, inserted.SourceModule,
                        inserted.AttemptCount, deleted.Status AS PreviousStatus
                    FROM {table} delivery INNER JOIN next_message next ON delivery.Id=next.Id;
                    """, new { lease, settings.Delivery.MaxAttempts, settings.Delivery.LeaseSeconds, settings.FreshHeadStartSeconds }, cancellationToken: ct));
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }

            if (claim is null)
            {
                break;
            }

            UnifiedMessagingDiagnostics.RecordStage(routes.Module,
                claim.HandlerKey == ModuleMessagingRoutes.ConfirmationHandler ? "confirmation.inbox_claim" : "inbox.claim", claimStarted);
            UnifiedMessagingDiagnostics.Claims.Add(1, ModuleTag,
                new("kind", claim.HandlerKey == ModuleMessagingRoutes.ConfirmationHandler ? "confirmation_inbox" : "inbox"),
                new("state", claim.PreviousStatus == InboxStatus.Pending ? "new" : "retry"));
            if (claim.PreviousStatus == InboxStatus.Processing)
            {
                UnifiedMessagingDiagnostics.LeaseReclaims.Add(1, ModuleTag, new("kind", "inbox"));
            }

            await ProcessAsync(table, claim, lease, ct);
        }

        return processed;
    }

    private async Task ProcessAsync(string table, InboxWork claim, Guid lease, CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();
        try
        {
            await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            DbConnection connection = db.Database.GetDbConnection();
            DbTransaction sqlTransaction = transaction.GetDbTransaction();
            bool valid = await connection.ExecuteScalarAsync<bool>(new CommandDefinition($"""
                SELECT CONVERT(bit, CASE WHEN EXISTS (
                    SELECT 1 FROM {table} WITH (UPDLOCK, HOLDLOCK)
                    WHERE Id=@Id AND LeaseId=@lease AND Status=1 AND LeaseUntilUtc>SYSUTCDATETIME()
                ) THEN 1 ELSE 0 END);
                """, new { claim.Id, lease }, sqlTransaction, cancellationToken: ct));
            if (!valid)
            {
                UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                return;
            }

            transactions.Bind(transaction.TransactionId);
            ConfirmationUpdate? confirmation = null;
            if (claim.HandlerKey == ModuleMessagingRoutes.ConfirmationHandler)
            {
                if (claim.Type != ModuleMessagingRoutes.ConfirmationContract || claim.ContractVersion != 1)
                {
                    throw new JsonException("Unsupported stored confirmation contract identity.");
                }

                confirmation = await ConfirmAsync(connection, sqlTransaction, claim, ct);
            }
            else
            {
                ModuleMessagingRoutes.InboxRoute route = routes.Inbound.SingleOrDefault(item => item.HandlerKey == claim.HandlerKey
                    && item.ContractName == claim.Type && item.Version == claim.ContractVersion && item.Source == claim.SourceModule)
                    ?? throw new JsonException("No handler matches the stored inbox contract identity.");
                IIntegrationEvent payload = JsonSerializer.Deserialize(claim.Content, route.Contract, ModuleOutboxContracts.Serializer) as IIntegrationEvent
                    ?? throw new JsonException("Invalid stored inbox message.");
                if (payload.Id != claim.EventId || route.Source != claim.SourceModule)
                {
                    throw new JsonException("Stored inbox message identity mismatch.");
                }

                var handler = (IIntegrationEventHandler)services.GetRequiredService(route.Handler);
                await handler.Handle(payload, ct);
                // The handler owns its normal UnitOfWork save. The worker owns commit and will not save pending changes for it.
                transactions.EnsureCanCommit();
                if (db.ChangeTracker.HasChanges())
                {
                    throw new InvalidOperationException("The inbox handler returned with unsaved changes.");
                }
            }

            int updated = await connection.ExecuteAsync(new CommandDefinition($"""
                UPDATE {table}
                SET Status=3, ProcessedOnUtc=SYSUTCDATETIME(), LeaseId=NULL, LeaseUntilUtc=NULL, NextAttemptAtUtc=NULL, Error=NULL
                WHERE Id=@Id AND LeaseId=@lease AND Status=1 AND LeaseUntilUtc>SYSUTCDATETIME();
                """, new { claim.Id, lease }, sqlTransaction, cancellationToken: ct));
            if (updated != 1)
            {
                UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                return;
            }

            ct.ThrowIfCancellationRequested();
            await transaction.CommitAsync(ct);
            if (confirmation is not null)
            {
                UnifiedMessagingDiagnostics.ConfirmationLatency.Record(Math.Max(confirmation.Milliseconds, 0), ModuleTag);
                if (confirmation.WasDeadLetter)
                {
                    UnifiedMessagingDiagnostics.LateConfirmations.Add(1, ModuleTag);
                }
            }
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            await RecordFailureAsync(table, claim, lease, exception, ct);
        }
        finally
        {
            transactions.DiscardChanges();
            transactions.Release();
            if (claim.HandlerKey == ModuleMessagingRoutes.ConfirmationHandler)
            {
                UnifiedMessagingDiagnostics.RecordStage(routes.Module, "confirmation.process", started);
            }
            UnifiedMessagingDiagnostics.InboxLatency.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, ModuleTag);
        }
    }

    private async Task<ConfirmationUpdate?> ConfirmAsync(DbConnection connection, DbTransaction transaction, InboxWork claim, CancellationToken ct)
    {
        ModuleMessageEnvelope.Receipt receipt = UnifiedInboxReceiver<TDbContext, TUnitOfWork>.ReadReceipt(claim.Content);
        if (receipt.Mode != ConfirmationMode.InboxPersisted || receipt.EventId != claim.EventId || receipt.MessageId == Guid.Empty
            || receipt.OriginalSource != routes.Module || receipt.Destination != claim.SourceModule
            || claim.MessageId != UnifiedEventPublisher<TDbContext, TDbContext>.StableDeliveryId(
                receipt.MessageId, receipt.Destination, receipt.OriginalSource, "confirmation"))
        {
            throw new JsonException("Stored inbox confirmation does not match its original delivery identity.");
        }

        string outbox = MessagingSql.Table<OutboxMessage>(db);
        long updateStarted = Stopwatch.GetTimestamp();
        ConfirmationUpdate? update = await connection.QuerySingleOrDefaultAsync<ConfirmationUpdate>(new CommandDefinition($"""
            UPDATE {outbox}
            SET Status=4, ConfirmedAtUtc=SYSUTCDATETIME(), NextAttemptAtUtc=NULL,
                LeaseId=NULL, LeaseUntilUtc=NULL, Error=NULL
            OUTPUT DATEDIFF_BIG(millisecond,inserted.OccurredOnUtc,inserted.ConfirmedAtUtc) AS Milliseconds,
                CONVERT(bit,CASE WHEN deleted.Status=6 OR deleted.DeadLetteredAtUtc IS NOT NULL THEN 1 ELSE 0 END) AS WasDeadLetter
            WHERE Id=@MessageId AND EventId=@EventId AND SourceModule=@OriginalSource AND TargetModule=@Destination
              AND EventKind=1 AND ConfirmationMode=1 AND Status IN (1,3,5,6);
            """, receipt, transaction, cancellationToken: ct));
        UnifiedMessagingDiagnostics.RecordStage(routes.Module, "confirmation.outbox_update", updateStarted);
        if (update is not null)
        {
            return update;
        }

        bool confirmed = await connection.ExecuteScalarAsync<bool>(new CommandDefinition($"""
            SELECT CONVERT(bit, CASE WHEN EXISTS (
                SELECT 1 FROM {outbox} WHERE Id=@MessageId AND EventId=@EventId
                    AND SourceModule=@OriginalSource AND TargetModule=@Destination AND EventKind=1 AND ConfirmationMode=1 AND Status=4
            ) THEN 1 ELSE 0 END);
            """, receipt, transaction, cancellationToken: ct));
        if (!confirmed)
        {
            throw new JsonException("Confirmation does not match an original module delivery.");
        }

        return null;
    }

    private async Task RecordFailureAsync(string table, InboxWork claim, Guid lease, Exception exception, CancellationToken ct)
    {
        string failure = exception.GetType().Name;
        bool permanent = exception is JsonException || claim.AttemptCount >= settings.Delivery.MaxAttempts;
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            int updated = await db.Database.GetDbConnection().ExecuteAsync(new CommandDefinition($"""
                UPDATE {table} SET Status=CASE WHEN @permanent=1 THEN 4 ELSE 2 END,
                    NextAttemptAtUtc=CASE WHEN @permanent=0 THEN DATEADD(millisecond,@delay,SYSUTCDATETIME()) END,
                    DeadLetteredAtUtc=CASE WHEN @permanent=1 THEN SYSUTCDATETIME() END,
                    Error=@failure, LeaseId=NULL, LeaseUntilUtc=NULL
                WHERE Id=@Id AND LeaseId=@lease AND Status=1 AND LeaseUntilUtc>SYSUTCDATETIME();
                """, new { claim.Id, lease, permanent, delay = settings.Delivery.RetryDelay(claim.AttemptCount), failure },
                cancellationToken: ct));
            if (updated == 1)
            {
                UnifiedMessagingDiagnostics.InboxFailures.Add(1, ModuleTag, new("action", permanent ? "dead_letter" : "retry"));
                if (permanent)
                {
                    UnifiedMessagingDiagnostics.DeadLetters.Add(1, ModuleTag, new("kind", "inbox"));
                }
                else
                {
                    UnifiedMessagingDiagnostics.Retries.Add(1, ModuleTag);
                }
            }
            else
            {
                UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Inbox {Module} failed for row {InboxId}. Type: {Failure}", routes.Module, claim.Id, failure);
        }
    }

    private KeyValuePair<string, object?> ModuleTag => new("module", routes.Module);

    private sealed record ConfirmationUpdate(long Milliseconds, bool WasDeadLetter);
    private sealed record InboxWork(Guid Id, Guid? MessageId, string Content, string Type, int ContractVersion, string HandlerKey, Guid EventId, string SourceModule,
        int AttemptCount, InboxStatus PreviousStatus);
}
#pragma warning restore S2077
