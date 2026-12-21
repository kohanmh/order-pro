using System.Data.Common;
using System.Diagnostics;
using static OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox.ModuleOutboxDiagnostics;
using System.Text.Json;
using Dapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

// SQL Values are parameters. The only interpolated identifier comes from EF metadata and is provider-quoted.
#pragma warning disable S2077

public sealed class ModuleOutboxDispatcher<TDbContext> where TDbContext : DbContext
{
    private static readonly KeyValuePair<string, object?> Module = new("db.context", typeof(TDbContext).Name);

    private readonly TDbContext context;
    private readonly IBus bus;
    private readonly ModuleOutboxOptions options;
    private readonly IReadOnlyDictionary<string, Type> contracts;
    private readonly ILogger<ModuleOutboxDispatcher<TDbContext>> logger;
    private readonly string table;

    internal ModuleOutboxDispatcher(TDbContext context, IBus bus, ModuleOutboxOptions options,
        ModuleOutboxContracts contracts, ILogger<ModuleOutboxDispatcher<TDbContext>> logger)
    {
        this.context = context;
        this.bus = bus;
        this.options = options;
        this.contracts = contracts.Types;
        this.logger = logger;

        Microsoft.EntityFrameworkCore.Metadata.IEntityType model = context.Model.FindEntityType(typeof(ModuleOutboxMessage))
            ?? throw new InvalidOperationException("The owning DbContext has no module outbox mapping.");
        ISqlGenerationHelper sql = context.GetService<ISqlGenerationHelper>();
        table = sql.DelimitIdentifier(model.GetTableName()!, model.GetSchema());
    }

    /// <summary>Claims committed messages and attempts at most one publish per claimed lease.</summary>
    public async Task<int> DispatchBatchAsync(CancellationToken cancellationToken = default)
    {
        await OpenAsync(cancellationToken);
        DbConnection connection = context.Database.GetDbConnection();
        int claimed = 0;
        for (; claimed < options.BatchSize; claimed++)
        {
            var lease = Guid.NewGuid();
            long claimStarted = Stopwatch.GetTimestamp();
            ModuleOutboxMessage? message = await connection.QuerySingleOrDefaultAsync<ModuleOutboxMessage>(new CommandDefinition($"""
                ;WITH next_message AS (
                    SELECT TOP (1) * FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
                    WHERE DeliveredAt IS NULL AND FailedAt IS NULL AND AvailableAt <= SYSUTCDATETIME()
                      AND (LeaseUntil IS NULL OR LeaseUntil <= SYSUTCDATETIME()) AND Attempts < @MaxAttempts
                    ORDER BY AvailableAt, EnqueuedAt, Id
                )
                UPDATE next_message
                SET LeaseId = @lease, LeaseUntil = DATEADD(second, @LeaseSeconds, SYSUTCDATETIME()), Attempts = Attempts + 1
                OUTPUT INSERTED.*;
                """, new { lease, options.LeaseSeconds, options.MaxAttempts }, cancellationToken: cancellationToken));
            SqlDuration.Record(Stopwatch.GetElapsedTime(claimStarted).TotalMilliseconds, Module);
            if (message is null)
            {
                break;
            }

            // Release the database connection while waiting for the broker.
            await context.Database.CloseConnectionAsync();
            await DispatchAsync(message, lease, claimStarted, cancellationToken);
        }

        return claimed;
    }

    /// <summary>Requeues a reconciled failed message with its original message identity.</summary>
    public async Task<bool> RequeueFailedAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        await OpenAsync(cancellationToken);
        int updated = await context.Database.GetDbConnection().ExecuteAsync(new CommandDefinition($"""
            UPDATE {table}
            SET FailedAt = NULL, Failure = NULL, Attempts = 0, AvailableAt = SYSUTCDATETIME(), LeaseUntil = NULL, LeaseId = NULL
            WHERE Id = @messageId AND FailedAt IS NOT NULL AND DeliveredAt IS NULL;
            """, new { messageId }, cancellationToken: cancellationToken));
        return updated == 1;
    }

    internal async Task MaintainAsync(CancellationToken cancellationToken)
    {
        await OpenAsync(cancellationToken);
        DbConnection connection = context.Database.GetDbConnection();
        await connection.ExecuteAsync(new CommandDefinition($"""
            UPDATE TOP (@BatchSize) {table}
            SET FailedAt = SYSUTCDATETIME(), Failure = 'LeaseExhausted', LeaseUntil = NULL, LeaseId = NULL
            WHERE DeliveredAt IS NULL AND FailedAt IS NULL AND Attempts >= @MaxAttempts
                AND (LeaseUntil IS NULL OR LeaseUntil <= SYSUTCDATETIME());

            DELETE TOP (@BatchSize) FROM {table}
            WHERE DeliveredAt < DATEADD(hour, -@DeliveredRetentionHours, SYSUTCDATETIME());
            """, new { options.BatchSize, options.MaxAttempts, options.DeliveredRetentionHours }, cancellationToken: cancellationToken));

        (long pending, long? oldest) = await connection.QuerySingleAsync<(long, long?)>(new CommandDefinition($"""
            SELECT COUNT_BIG(*), DATEDIFF_BIG(millisecond, MIN(EnqueuedAt), SYSUTCDATETIME())
            FROM {table} WHERE DeliveredAt IS NULL AND FailedAt IS NULL;
            """, cancellationToken: cancellationToken));
        long failed = await connection.ExecuteScalarAsync<long>(new CommandDefinition($"""
            SELECT COUNT_BIG(*) FROM {table} WHERE FailedAt IS NOT NULL;
            """, cancellationToken: cancellationToken));
        Pending.Record(pending, Module);
        Failed.Record(failed, Module);
        Oldest.Record(Math.Max(oldest ?? 0, 0), Module);
    }

    private async Task DispatchAsync(ModuleOutboxMessage message, Guid lease, long claimStarted, CancellationToken cancellationToken)
    {
        using Activity? activity = Tracing.StartActivity("module.outbox.deliver", ActivityKind.Producer);
        activity?.SetTag(Module.Key, Module.Value);
        activity?.SetTag("messaging.message.id", message.Id);
        activity?.SetTag("messaging.message.conversation_id", message.ConversationId);
        activity?.SetTag("messaging.message.correlation_id", message.CorrelationId);
        activity?.SetTag("messaging.operation.attempt", message.Attempts);
        if (message.Attempts > 1)
        {
            Reattempts.Add(1, Module);
        }

        string? failure = null;
        bool permanent = false;

        try
        {
            if (!contracts.TryGetValue(message.Contract, out Type? contract))
            {
                throw new JsonException("Unregistered outbox contract.");
            }

            JsonSerializerOptions serializer = ModuleOutboxContracts.Serializer;
            object body = JsonSerializer.Deserialize(message.Body, contract, serializer)
                ?? throw new JsonException("Outbox body is missing.");
            Dictionary<string, string>? headers = message.Headers is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(message.Headers, serializer);
            if (Stopwatch.GetElapsedTime(claimStarted) >= TimeSpan.FromSeconds(options.LeaseSeconds - options.PublishTimeoutSeconds))
            {
                ExpiredClaims.Add(1, Module);
                return;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.PublishTimeoutSeconds));

            if (message.Destination is null)
            {
                await bus.Publish(body, contract, Pipe.Execute<PublishContext>(send => SetMetadata(send, message, headers)), timeout.Token);
            }
            else
            {
                ISendEndpoint endpoint = await bus.GetSendEndpoint(new Uri(message.Destination)).WaitAsync(timeout.Token);
                await endpoint.Send(body, contract, Pipe.Execute<SendContext>(send => SetMetadata(send, message, headers)), timeout.Token);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            failure = exception.GetType().Name;
            permanent = exception is JsonException or UriFormatException or NotSupportedException;
            PublishFailures.Add(1, Module);
            activity?.SetStatus(ActivityStatusCode.Error, failure);
        }

        bool exhausted = permanent || message.Attempts >= options.MaxAttempts;
        long updateStarted = Stopwatch.GetTimestamp();
        await OpenAsync(cancellationToken);
        long? deliveryMilliseconds = await context.Database.GetDbConnection().QuerySingleOrDefaultAsync<long?>(new CommandDefinition($"""
            UPDATE {table}
            SET LeaseId = NULL, LeaseUntil = NULL, Failure = @failure,
                AvailableAt = DATEADD(millisecond, @delay, SYSUTCDATETIME()),
                DeliveredAt = CASE WHEN @failure IS NULL THEN SYSUTCDATETIME() END,
                FailedAt = CASE WHEN @failure IS NOT NULL AND @exhausted = 1 THEN SYSUTCDATETIME() END
            OUTPUT DATEDIFF_BIG(millisecond, INSERTED.EnqueuedAt, SYSUTCDATETIME())
            WHERE Id = @Id AND LeaseId = @lease AND LeaseUntil > SYSUTCDATETIME()
                AND DeliveredAt IS NULL AND FailedAt IS NULL;
            """, new { message.Id, lease, failure, exhausted, delay = options.RetryDelay(message.Attempts) },
            cancellationToken: cancellationToken));
        SqlDuration.Record(Stopwatch.GetElapsedTime(updateStarted).TotalMilliseconds, Module);
        if (deliveryMilliseconds is null)
        {
            ExpiredClaims.Add(1, Module);
            return;
        }

        if (failure is null)
        {
            Delivered.Add(1, Module);
            Latency.Record(Math.Max(deliveryMilliseconds.Value, 0), Module);
        }
        else
        {
            if (!exhausted)
            {
                Retries.Add(1, Module);
            }

            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Outbox {Module} publish failed for {MessageId} ({CorrelationId}) on attempt {Attempt}. Failed: {Exhausted}. Type: {Failure}",
                    Module.Value, message.Id, message.CorrelationId, message.Attempts, exhausted, failure);
            }
        }
    }

    private Task OpenAsync(CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is not null || System.Transactions.Transaction.Current is not null)
        {
            throw new InvalidOperationException("Outbox dispatch requires its own context scope without an ambient transaction.");
        }

        return context.Database.GetDbConnection().State == System.Data.ConnectionState.Open
            ? Task.CompletedTask
            : context.Database.OpenConnectionAsync(cancellationToken);
    }

    private static void SetMetadata(SendContext context, ModuleOutboxMessage message, Dictionary<string, string>? headers)
    {
        context.MessageId = message.Id;
        context.CorrelationId = message.CorrelationId;
        context.ConversationId = message.ConversationId;
        context.RequestId = message.RequestId;
        if (message.RoutingKey is not null)
        {
            context.SetRoutingKey(message.RoutingKey);
        }

        if (headers is not null)
        {
            foreach ((string key, string value) in headers)
            {
                context.Headers.Set(key, value);
            }
        }
    }
}
