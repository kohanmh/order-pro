using Microsoft.Extensions.Logging;
using System.Data;
using System.Data.Common;
using System.Text.Json;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
internal sealed class UnifiedDomainOutboxProcessor<TDbContext, TUnitOfWork>(
    TDbContext db, TUnitOfWork unitOfWork, IServiceProvider services, ModuleMessagingRoutes routes,
    ModuleMessagingOptions settings, ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork> transactions)
    where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
{
    private const string HandlerSavepoint = "UnifiedDomainHandlers";

    internal async Task ProcessAsync(CancellationToken ct)
    {
        if (routes.Domain.Count == 0)
        {
            return;
        }

        string table = MessagingSql.Table<OutboxMessage>(db);
        string claimHead = MessagingSql.FairClaim(table, "EventKind=0 AND Status IN (0,5) AND AttemptCount < @MaxAttempts");
        for (int attempt = 0; attempt < settings.Delivery.BatchSize; attempt++)
        {
            if (!await ProcessOneAsync(table, claimHead, ct))
            {
                break;
            }
        }
    }

    private async Task<bool> ProcessOneAsync(string table, string claimHead, CancellationToken ct)
    {
        DomainWork? row = null;
        Exception? handlerFailure = null;
        try
        {
            await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            DbTransaction sqlTransaction = transaction.GetDbTransaction();
            DbConnection connection = db.Database.GetDbConnection();
            row = await connection.QuerySingleOrDefaultAsync<DomainWork>(new CommandDefinition($"""
                {claimHead}
                SELECT delivery.Id, delivery.Type, delivery.Content, delivery.AttemptCount
                FROM {table} delivery WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                INNER JOIN next_message next ON delivery.Id=next.Id;
                """, new { settings.Delivery.MaxAttempts, settings.FreshHeadStartSeconds }, sqlTransaction, cancellationToken: ct));
            if (row is null)
            {
                return false;
            }

            if (transaction.SupportsSavepoints)
            {
                await transaction.CreateSavepointAsync(HandlerSavepoint, ct);
            }

            try
            {
                Type contract = routes.Domain.Keys.SingleOrDefault(type => type.FullName == row.Type)
                    ?? throw new JsonException("Unknown internal domain contract.");
                IDomainEvent payload = JsonSerializer.Deserialize(row.Content, contract, ModuleOutboxContracts.Serializer) as IDomainEvent
                    ?? throw new JsonException("Invalid internal domain event.");
                if (payload.Id != row.Id)
                {
                    throw new JsonException("Invalid internal domain event identifier.");
                }

                db.SavingChanges += RejectHandlerSave;
                try
                {
                    // All handlers for this internal event stage work under one transaction.
                    foreach (Type handlerType in routes.Domain[contract])
                    {
                        var handler = (IDomainEventHandler)services.GetRequiredService(handlerType);
                        await handler.Handle(payload, ct);
                    }
                }
                finally
                {
                    db.SavingChanges -= RejectHandlerSave;
                }

                await unitOfWork.SaveChangesAsync(ct);
                int marked = await connection.ExecuteAsync(new CommandDefinition($"""
                    UPDATE {table}
                    SET Status=2, ProcessedOnUtc=SYSUTCDATETIME(), NextAttemptAtUtc=NULL, Error=NULL,
                        AttemptCount=AttemptCount+1, LastAttemptAtUtc=SYSUTCDATETIME()
                    WHERE Id=@Id AND EventKind=0 AND Status IN (0,5) AND AttemptCount=@AttemptCount;
                    """, new { row.Id, row.AttemptCount }, sqlTransaction, cancellationToken: ct));
                if (marked != 1)
                {
                    throw new InvalidOperationException("The domain delivery lost ownership before completion.");
                }
            }
            catch (Exception exception) when (!ct.IsCancellationRequested && transaction.SupportsSavepoints)
            {
                handlerFailure = exception;
                // The claim lock was taken before the savepoint. Keep ownership while discarding handler work.
                await transaction.RollbackToSavepointAsync(HandlerSavepoint, ct);
                transactions.DiscardChanges();
                await RecordFailureAsync(table, row, exception, connection, sqlTransaction, ct);
            }

            ct.ThrowIfCancellationRequested();
            await transaction.CommitAsync(ct);
            return true;
        }
        catch (Exception exception) when (row is not null && !ct.IsCancellationRequested)
        {
            // A deadlock victim or a failed connection can invalidate the transaction and its savepoint.
            // A new guarded update can only affect the same unfinished attempt.
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                await RecordFailureAsync(table, row, handlerFailure ?? exception, db.Database.GetDbConnection(), null, ct);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
            return true;
        }
        finally
        {
            transactions.DiscardChanges();
        }
    }

    private async Task RecordFailureAsync(string table, DomainWork row, Exception exception,
        DbConnection connection, DbTransaction? transaction, CancellationToken ct)
    {
        int attempt = row.AttemptCount + 1;
        DomainDeliveryFailure? policy = routes.ClassifyDomainFailure(exception, attempt);
        bool exhausted = exception is JsonException || policy?.Terminal == true || attempt >= settings.Delivery.MaxAttempts;
        string failure = policy?.Error ?? exception.GetType().Name;
        int delay = policy is null ? settings.Delivery.RetryDelay(attempt) : Math.Clamp(policy.RetryMilliseconds, 1, 3_600_000);
        int updated = await connection.ExecuteAsync(new CommandDefinition($"""
            UPDATE {table}
            SET Status=CASE WHEN @exhausted=1 THEN 6 ELSE 5 END, Error=@failure,
                AttemptCount=AttemptCount+1, LastAttemptAtUtc=SYSUTCDATETIME(),
                DeadLetteredAtUtc=CASE WHEN @exhausted=1 THEN SYSUTCDATETIME() ELSE DeadLetteredAtUtc END,
                NextAttemptAtUtc=CASE WHEN @exhausted=0 THEN DATEADD(millisecond,@delay,SYSUTCDATETIME()) END
            WHERE Id=@Id AND EventKind=0 AND Status IN (0,5) AND AttemptCount=@AttemptCount;
            """, new { row.Id, row.AttemptCount, exhausted, failure,
            delay }, transaction, cancellationToken: ct));
        if (updated == 1 && exhausted)
        {
            UnifiedMessagingDiagnostics.DeadLetters.Add(1, new("module", routes.Module), new("kind", "domain"));
            if (policy is not null)
            {
                ILogger<UnifiedDomainOutboxProcessor<TDbContext, TUnitOfWork>> logger =
                    services.GetRequiredService<ILogger<UnifiedDomainOutboxProcessor<TDbContext, TUnitOfWork>>>();
                if (logger.IsEnabled(LogLevel.Critical))
                {
                    logger.LogCritical("Domain outbox requires manual recovery: Module={Module}, OutboxMessageId={OutboxMessageId}, Contract={Contract}, AttemptCount={AttemptCount}, Reason={Reason}",
                    routes.Module, row.Id, row.Type, attempt, failure);
                }
            }
        }
    }

    private static void RejectHandlerSave(object? sender, SavingChangesEventArgs args) =>
        throw new InvalidOperationException("Internal domain handlers stage changes. The worker owns the save.");

    private sealed record DomainWork(Guid Id, string Type, string Content, int AttemptCount);
}
#pragma warning restore S2077
