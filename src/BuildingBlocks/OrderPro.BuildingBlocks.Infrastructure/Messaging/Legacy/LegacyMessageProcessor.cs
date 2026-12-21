using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Reflection;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Serialization;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Legacy;

// SQL identifiers are taken from the owning EF model and quoted by the SQL provider.
#pragma warning disable S2077
public sealed class LegacyMessageProcessor<TDbContext>(
    TDbContext context, IServiceScopeFactory scopes, ILogger<LegacyMessageProcessor<TDbContext>> logger)
    where TDbContext : DbContext
{
    public async Task StoreInboxAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (integrationEvent.Id == Guid.Empty)
        {
            throw new InvalidOperationException("The legacy inbox requires a stable message identifier.");
        }

        string table = Table<InboxMessage>();
        string type = integrationEvent.GetType().Name;
        string content = JsonConvert.SerializeObject(integrationEvent, SerializerSettings.Instance);
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            DbConnection connection = context.Database.GetDbConnection();
            await using DbTransaction transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            string? existing = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition($"""
                DECLARE @existing nvarchar(max);
                SELECT @existing = Content FROM {table} WITH (UPDLOCK, HOLDLOCK) WHERE Id = @Id;
                IF @existing IS NULL
                    INSERT INTO {table}(Id, Type, Content, OccurredOnUtc) VALUES (@Id, @type, @content, @OccurredOnUtc);
                ELSE
                    SELECT @existing;
                """, new { integrationEvent.Id, type, content, integrationEvent.OccurredOnUtc },
                transaction: transaction, cancellationToken: cancellationToken));
            if (existing is not null && !string.Equals(existing, content, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The inbox message identifier is already in use.");
            }

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    public Task ExecuteInboxHandlerOnceAsync(Guid id, string name, Func<CancellationToken, Task> handle,
        CancellationToken cancellationToken) =>
        ExecuteHandlerOnceAsync<InboxMessageConsumer>("InboxMessageId", id, name, handle, cancellationToken);

    private async Task ExecuteHandlerOnceAsync<TReceipt>(string idColumn, Guid id, string name,
        Func<CancellationToken, Task> handle, CancellationToken cancellationToken) where TReceipt : class
    {
        string table = Table<TReceipt>();
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            bool exists = await context.Database.GetDbConnection().ExecuteScalarAsync<bool>(new CommandDefinition($"""
                SELECT CONVERT(bit, CASE WHEN EXISTS (
                    SELECT 1 FROM {table} WHERE {idColumn} = @id AND Name = @name
                ) THEN 1 ELSE 0 END);
                """, new { id, name }, cancellationToken: cancellationToken));
            if (exists)
            {
                return;
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }

        // The processing transaction holds the inbox row. The business handler owns its own transaction.
        await handle(cancellationToken);
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await context.Database.GetDbConnection().ExecuteAsync(new CommandDefinition($"""
                INSERT INTO {table}({idColumn}, Name)
                SELECT @id, @name WHERE NOT EXISTS (
                    SELECT 1 FROM {table} WITH (UPDLOCK, HOLDLOCK) WHERE {idColumn} = @id AND Name = @name
                )
                """, new { id, name }, cancellationToken: cancellationToken));
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    public Task ProcessInboxAsync(Assembly assembly, IReadOnlyCollection<Type> contracts, int batchSize,
        CancellationToken cancellationToken) =>
        ProcessAsync<InboxMessage>(batchSize, contracts, notBeforeUtc: null, async (message, scope, token) =>
        {
            var integrationEvent = (IIntegrationEvent)message;
            IIntegrationEventHandler[] handlers = [.. IntegrationEventHandlersFactory.GetHandlers(
                message.GetType(), scope, assembly)];
            if (handlers.Length == 0)
            {
                throw new JsonSerializationException("No integration event handler is registered.");
            }

            foreach (IIntegrationEventHandler handler in handlers)
            {
                await handler.Handle(integrationEvent, token);
            }
        }, cancellationToken);

    public Task ProcessDomainOutboxAsync(Assembly assembly, IReadOnlyCollection<Type> contracts, int batchSize,
        DateTime notBeforeUtc, CancellationToken cancellationToken)
    {
        if (contracts.Count == 0)
        {
            return Task.CompletedTask;
        }

        return ProcessAsync<OutboxMessage>(batchSize, contracts, notBeforeUtc, async (message, scope, token) =>
        {
            var domainEvent = (IDomainEvent)message;
            IDomainEventHandler[] handlers = [.. DomainEventHandlersFactory.GetHandlers(message.GetType(), scope, assembly)];
            if (handlers.Length == 0)
            {
                throw new JsonSerializationException("No domain event handler is registered.");
            }

            foreach (IDomainEventHandler handler in handlers)
            {
                await scope.GetRequiredService<LegacyMessageProcessor<TDbContext>>().ExecuteHandlerOnceAsync<OutboxMessageConsumer>(
                    "OutboxMessageId", domainEvent.Id, handler.GetType().Name, ct => handler.Handle(domainEvent, ct), token);
            }
        }, cancellationToken);
    }

    // Hosting code must authorize the requested id and reconcile its previous business outcome.
    public async Task<bool> RequeueFailedAsync(Guid id, bool domainOutbox, CancellationToken cancellationToken)
    {
        string table = domainOutbox ? Table<OutboxMessage>() : Table<InboxMessage>();
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            int rows = await context.Database.GetDbConnection().ExecuteAsync(new CommandDefinition($"""
                UPDATE {table}
                SET AttemptCount = 0, LastAttemptAtUtc = NULL, NextAttemptAtUtc = NULL, DeadLetteredAtUtc = NULL
                WHERE Id = @id AND ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NOT NULL;
                """, new { id }, cancellationToken: cancellationToken));
            return rows == 1;
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private async Task ProcessAsync<TMessage>(int batchSize, IReadOnlyCollection<Type> contracts, DateTime? notBeforeUtc,
        Func<object, IServiceProvider, CancellationToken, Task> handle, CancellationToken cancellationToken)
        where TMessage : class
    {
        const int maxAttempts = 6;
        string table = Table<TMessage>();
        string previousModeOnly = context.Model.FindEntityType(typeof(TMessage))?.FindProperty("Status") is null
            ? ""
            : "AND Status IS NULL";
        var byName = contracts.ToDictionary(type => type.Name, StringComparer.Ordinal);
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            DbConnection connection = context.Database.GetDbConnection();
            for (int i = 0; i < batchSize; i++)
            {
                await using DbTransaction transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
                Message? message = await connection.QuerySingleOrDefaultAsync<Message>(new CommandDefinition($"""
                    SELECT TOP (1) Id, Type, Content, AttemptCount
                    FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                    WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL
                        AND (NextAttemptAtUtc IS NULL OR NextAttemptAtUtc <= SYSUTCDATETIME())
                        AND (@notBeforeUtc IS NULL OR OccurredOnUtc >= @notBeforeUtc)
                        {previousModeOnly}
                    ORDER BY OccurredOnUtc, Id
                    """, new { notBeforeUtc }, transaction, cancellationToken: cancellationToken));
                if (message is null)
                {
                    break;
                }

                // Keep the row lock until the outcome is recorded. A terminated process releases it.
                var module = new KeyValuePair<string, object?>("db.context", typeof(TDbContext).Name);
                int attempt = message.AttemptCount + 1;
                long started = Stopwatch.GetTimestamp();
                string? failure = null;
                bool permanent = false;
                try
                {
                    if (!byName.TryGetValue(message.Type, out Type? contract))
                    {
                        throw new JsonSerializationException("Unregistered legacy message contract.");
                    }

                    object payload = JsonConvert.DeserializeObject(message.Content, contract, SerializerSettings.ExplicitContractReader)
                        ?? throw new JsonSerializationException("Missing legacy message body.");
                    Guid payloadId = payload is IIntegrationEvent integrationEvent ? integrationEvent.Id : ((IDomainEvent)payload).Id;
                    if (payloadId == Guid.Empty || payloadId != message.Id)
                    {
                        throw new JsonSerializationException("Legacy message identity mismatch.");
                    }

                    await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                    await handle(payload, scope.ServiceProvider, cancellationToken);
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    permanent = exception is JsonException or OrderProException
                        || PersistenceExceptionClassifier.Classify(exception).Kind is PersistenceFailure.Constraint or PersistenceFailure.UniqueConstraint;
                    failure = exception.GetType().Name;
                    ModuleInboxDiagnostics.LegacyFailures.Add(1, module);
                }

                cancellationToken.ThrowIfCancellationRequested();
                bool exhausted = failure is not null && (permanent || attempt >= maxAttempts);
                int delay = 1 << Math.Clamp(attempt - 1, 0, maxAttempts - 1);
                await connection.ExecuteAsync(new CommandDefinition($"""
                    UPDATE {table}
                    SET AttemptCount = @attempt, LastAttemptAtUtc = SYSUTCDATETIME(), Error = @failure,
                        ProcessedOnUtc = CASE WHEN @failure IS NULL THEN SYSUTCDATETIME() END,
                        NextAttemptAtUtc = CASE WHEN @failure IS NOT NULL AND @exhausted = 0
                            THEN DATEADD(second, @delay, SYSUTCDATETIME()) END,
                        DeadLetteredAtUtc = CASE WHEN @exhausted = 1 THEN SYSUTCDATETIME() END
                    WHERE Id = @Id
                    """, new { message.Id, attempt, failure, exhausted, delay }, transaction, cancellationToken: cancellationToken));
                await transaction.CommitAsync(cancellationToken);
                ModuleInboxDiagnostics.LegacyDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, module);
                if (failure is not null && logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning("Legacy message {MessageId} failed on attempt {Attempt}. Dead letter: {DeadLetter}. Type: {Failure}",
                        message.Id, attempt, exhausted, failure);
                }
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private string Table<TEntity>() where TEntity : class
    {
        IEntityType entity = context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException("The owning context has no legacy message mapping.");
        return context.GetService<ISqlGenerationHelper>().DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
    }

    private sealed record Message(Guid Id, string Type, string Content, int AttemptCount);
}
#pragma warning restore S2077
