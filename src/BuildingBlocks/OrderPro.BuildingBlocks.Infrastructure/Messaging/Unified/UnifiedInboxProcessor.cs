using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Data;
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
    internal async Task<int> ProcessBatchAsync(CancellationToken ct, ConfirmationPriority? priority = null)
    {
        string table = MessagingSql.Table<InboxMessage>(db);
        const string eligibility = """
            Status IN (0,1,2) AND AttemptCount < @MaxAttempts AND (LeaseUntilUtc IS NULL OR LeaseUntilUtc <= SYSUTCDATETIME())
            """;
        int processed = 0;
        bool batch = settings.ClaimBatchSize > 1;
        while (processed < settings.Delivery.BatchSize)
        {
            int take = Math.Min(settings.ClaimBatchSize, settings.Delivery.BatchSize - processed);
            long claimStarted = Stopwatch.GetTimestamp();
            var lease = Guid.NewGuid();
            List<InboxWork> claims;
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                const string receipts = " AND HandlerKey=@confirmationHandler";
                const string ordinary = " AND (HandlerKey<>@confirmationHandler OR HandlerKey IS NULL)";
                string claimHead = batch
                    ? MessagingSql.BatchClaim(table, eligibility, "ISNULL(HandlerKey,N'')=@confirmationHandler", priority is not null)
                    : priority?.PreferReceipt switch
                {
                    true => MessagingSql.FairClaim(table, eligibility, receipts, ordinary),
                    false => MessagingSql.FairClaim(table, eligibility, ordinary, receipts),
                    null => MessagingSql.FairClaim(table, eligibility)
                };
                string claimOrder = batch ? "next.ClaimOrder" : "CONVERT(bigint,1)";
                claims = (await db.Database.GetDbConnection().QueryAsync<InboxWork>(new CommandDefinition($"""
                    -- A pooled session can retain Serializable from Inbox work. READPAST requires Read Committed here.
                    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

                    {claimHead}
                    UPDATE delivery SET Status=1, LeaseId=@lease,
                        LeaseUntilUtc=DATEADD(second,@LeaseSeconds,SYSUTCDATETIME()),
                        LastAttemptAtUtc=SYSUTCDATETIME(), AttemptCount=AttemptCount+1
                    OUTPUT inserted.Id, inserted.MessageId, inserted.Content, inserted.Type, inserted.ContractVersion,
                        inserted.HandlerKey, inserted.EventId, inserted.SourceModule,
                        inserted.AttemptCount, deleted.Status AS PreviousStatus, {claimOrder} AS ClaimOrder
                    FROM {table} delivery INNER JOIN next_message next ON delivery.Id=next.Id;
                    """, new
                    {
                        lease, take, turn = priority?.Turn ?? 0, burst = priority?.Burst ?? 1,
                        settings.Delivery.MaxAttempts, settings.Delivery.LeaseSeconds, settings.FreshHeadStartSeconds,
                        confirmationHandler = ModuleMessagingRoutes.ConfirmationHandler
                    }, cancellationToken: ct))).AsList();
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }

            if (claims.Count == 0)
            {
                break;
            }

            string stage = claims[0].HandlerKey == ModuleMessagingRoutes.ConfirmationHandler
                ? "confirmation.inbox_claim" : "inbox.claim";
            UnifiedMessagingDiagnostics.RecordStage(routes.Module, batch ? "inbox.claim_batch" : stage, claimStarted);
            foreach (InboxWork claim in claims.OrderBy(item => item.ClaimOrder))
            {
                ct.ThrowIfCancellationRequested();
                priority?.Advance();
                UnifiedMessagingDiagnostics.Claims.Add(1, ModuleTag,
                    new("kind", claim.HandlerKey == ModuleMessagingRoutes.ConfirmationHandler ? "confirmation_inbox" : "inbox"),
                    new("state", claim.PreviousStatus == InboxStatus.Pending ? "new" : "retry"));
                if (claim.PreviousStatus == InboxStatus.Processing)
                {
                    UnifiedMessagingDiagnostics.LeaseReclaims.Add(1, ModuleTag, new("kind", "inbox"));
                }

                await ProcessAsync(table, claim, lease, ct);
                processed++;
            }
        }

        return processed;
    }

    private async Task ProcessAsync(string table, InboxWork claim, Guid lease, CancellationToken ct)
    {
        const int maxDeadlockRetries = 2;
        long started = Stopwatch.GetTimestamp();
        bool isConfirmation = claim.HandlerKey == ModuleMessagingRoutes.ConfirmationHandler;
        try
        {
            for (int retry = 0; retry <= maxDeadlockRetries; retry++)
            {
                try
                {
                    await ProcessTransactionAsync(table, claim, lease, isConfirmation, ct);
                    return;
                }
                catch (Exception exception) when (isConfirmation && retry < maxDeadlockRetries && !ct.IsCancellationRequested
                    && PersistenceExceptionClassifier.IsDeadlockVictim(exception))
                {
                    // SQL Server rolled back this database-only receipt attempt. Reuse the same lease
                    // and message identity, and let the next attempt validate the lease again.
                    UnifiedMessagingDiagnostics.Retries.Add(1, ModuleTag, new("kind", "confirmation_sql_deadlock"));
                    LogDeadlockRetry(claim.Id, retry + 1, PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber);
                    uint jitter = unchecked((uint)claim.Id.GetHashCode()) % 20;
                    await Task.Delay(TimeSpan.FromMilliseconds((20 << retry) + jitter), ct);
                }
            }
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            await RecordFailureAsync(table, claim, lease, exception, ct);
        }
        finally
        {
            if (isConfirmation)
            {
                UnifiedMessagingDiagnostics.RecordStage(routes.Module, "confirmation.process", started);
            }
            UnifiedMessagingDiagnostics.InboxLatency.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, ModuleTag);
        }
    }

    private void LogDeadlockRetry(Guid inboxId, int retry, int? sqlErrorNumber)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Inbox {Module} confirmation {InboxId} retry {Retry}. SQL error: {SqlErrorNumber}",
                routes.Module, inboxId, retry, sqlErrorNumber);
        }
    }

    private async Task ProcessTransactionAsync(string table, InboxWork claim, Guid lease, bool isConfirmation, CancellationToken ct)
    {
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
            MessagingConfirmation.Update? confirmation = null;
            if (isConfirmation)
            {
                if (claim.Type != ModuleMessagingRoutes.ConfirmationContract || claim.ContractVersion != 1)
                {
                    throw new JsonException("Unsupported stored confirmation contract identity.");
                }

                confirmation = await ConfirmAsync(sqlTransaction, claim, ct);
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
            confirmation?.RecordCommitted(ModuleTag);
        }
        finally
        {
            transactions.DiscardChanges();
            transactions.Release();
        }
    }

    private Task<MessagingConfirmation.Update> ConfirmAsync(DbTransaction transaction, InboxWork claim, CancellationToken ct)
    {
        ModuleMessageEnvelope.Receipt receipt = UnifiedInboxReceiver<TDbContext, TUnitOfWork>.ReadReceipt(claim.Content);
        if (!MessagingConfirmation.Matches<TDbContext>(receipt, claim.MessageId, claim.EventId, routes.Module, claim.SourceModule))
        {
            throw new JsonException("Stored inbox confirmation does not match its original delivery identity.");
        }

        return MessagingConfirmation.ApplyAsync(db, transaction, receipt, routes.Module, ct);
    }

    private async Task RecordFailureAsync(string table, InboxWork claim, Guid lease, Exception exception, CancellationToken ct)
    {
        int? sqlErrorNumber = PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber;
        string failure = sqlErrorNumber is int number
            ? string.Create(CultureInfo.InvariantCulture, $"{exception.GetType().Name}:{number}")
            : exception.GetType().Name;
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
            logger.LogWarning("Inbox {Module} failed for row {InboxId}. Type: {Failure}; SQL error: {SqlErrorNumber}",
                routes.Module, claim.Id, exception.GetType().Name, sqlErrorNumber);
        }
    }

    private KeyValuePair<string, object?> ModuleTag => new("module", routes.Module);

    private sealed record InboxWork(Guid Id, Guid? MessageId, string Content, string Type, int ContractVersion, string HandlerKey, Guid EventId, string SourceModule,
        int AttemptCount, InboxStatus PreviousStatus, long ClaimOrder);
}
#pragma warning restore S2077
