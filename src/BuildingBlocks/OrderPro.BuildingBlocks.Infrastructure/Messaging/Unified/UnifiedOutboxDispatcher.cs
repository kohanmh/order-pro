using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Dapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
internal sealed class UnifiedOutboxDispatcher<TDbContext>(
    TDbContext db, IBus bus, ModuleMessagingRoutes routes, ModuleMessagingOptions settings,
    ILogger<UnifiedOutboxDispatcher<TDbContext>> logger) where TDbContext : DbContext
{
    internal async Task<int> DispatchBatchAsync(CancellationToken ct)
    {
        string table = MessagingSql.Table<OutboxMessage>(db);
        string claimHead = MessagingSql.FairClaim(table, """
            EventKind IN (1,2) AND Status IN (0,1,3,5) AND AttemptCount < @MaxAttempts
              AND (Status<>3 OR ConfirmationAttemptCount<@ConfirmationRetryLimit)
              AND (LeaseUntilUtc IS NULL OR LeaseUntilUtc<=SYSUTCDATETIME())
            """);
        int dispatched = 0;
        for (; dispatched < settings.Delivery.BatchSize; dispatched++)
        {
            var lease = Guid.NewGuid();
            long started = Stopwatch.GetTimestamp();
            OutboxWork? claim;
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                claim = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<OutboxWork>(new CommandDefinition($"""
                    -- A pooled session can retain Serializable from Inbox work. READPAST requires Read Committed here.
                    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

                    {claimHead}
                    UPDATE delivery SET Status=1, LeaseId=@lease,
                        LeaseUntilUtc=DATEADD(second,@LeaseSeconds,SYSUTCDATETIME()),
                        LastAttemptAtUtc=SYSUTCDATETIME(), AttemptCount=AttemptCount+1,
                        ConfirmationAttemptCount=ConfirmationAttemptCount+CASE WHEN Status=3 THEN 1 ELSE 0 END
                    OUTPUT inserted.Id, inserted.EventId, inserted.Type, inserted.Content, inserted.ContractVersion,
                        inserted.EventKind, inserted.SourceModule, inserted.TargetModule, inserted.Destination, inserted.RoutingKey,
                        inserted.CorrelationId, inserted.CausationId, inserted.Headers, inserted.ConfirmationMode,
                        inserted.ConfirmationTimeout, inserted.AttemptCount, deleted.Status AS PreviousStatus
                    FROM {table} delivery INNER JOIN next_message next ON delivery.Id=next.Id;
                    """, new { lease, settings.Delivery.MaxAttempts, settings.Delivery.LeaseSeconds, settings.ConfirmationRetryLimit, settings.FreshHeadStartSeconds },
                    cancellationToken: ct));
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
                claim.EventKind == EventKind.Confirmation ? "confirmation.claim" : "outbox.claim", started);

            string kind = claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration";
            UnifiedMessagingDiagnostics.Claims.Add(1, ModuleTag, new("kind", kind),
                new("state", claim.PreviousStatus == OutboxStatus.Pending ? "new" : "retry"));
            if (claim.PreviousStatus == OutboxStatus.Publishing)
            {
                UnifiedMessagingDiagnostics.LeaseReclaims.Add(1, ModuleTag, new("kind", kind));
            }
            else if (claim.PreviousStatus == OutboxStatus.AwaitingConfirmation)
            {
                UnifiedMessagingDiagnostics.ConfirmationRetries.Add(1, ModuleTag, new("side", "source"));
            }

            if (Stopwatch.GetElapsedTime(started) >= TimeSpan.FromSeconds(settings.Delivery.LeaseSeconds - settings.Delivery.PublishTimeoutSeconds))
            {
                UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                continue;
            }

            await DeliverAsync(table, claim, lease, ct);
        }

        return dispatched;
    }

    private async Task DeliverAsync(string table, OutboxWork claim, Guid lease, CancellationToken ct)
    {
        string? failure = null;
        bool exhausted = false;
        long publishStarted = Stopwatch.GetTimestamp();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.Delivery.PublishTimeoutSeconds));
            await PublishAsync(claim, timeout.Token);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            failure = exception.GetType().Name;
            exhausted = exception is JsonException or UriFormatException || claim.AttemptCount >= settings.Delivery.MaxAttempts;
        }

        finally
        {
            UnifiedMessagingDiagnostics.RecordStage(routes.Module,
                claim.EventKind == EventKind.Confirmation ? "confirmation.publish" : "outbox.publish", publishStarted);
        }

        if (failure is not null && logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Outbox {Module} failed for message {MessageId}. Type: {Failure}", routes.Module, claim.Id, failure);
        }

        long statusStarted = Stopwatch.GetTimestamp();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            long? elapsed = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<long?>(new CommandDefinition($"""
                UPDATE {table}
                SET Status=CASE WHEN @failure IS NULL THEN CASE WHEN ConfirmationMode=1 THEN 3 ELSE 2 END
                                WHEN @exhausted=1 THEN 6 ELSE 5 END,
                    AttemptCount=CASE WHEN @failure IS NULL AND ConfirmationMode=1 THEN 0 ELSE AttemptCount END,
                    PublishedAtUtc=CASE WHEN @failure IS NULL THEN COALESCE(PublishedAtUtc,SYSUTCDATETIME()) ELSE PublishedAtUtc END,
                    ProcessedOnUtc=CASE WHEN @failure IS NULL AND ConfirmationMode=0 THEN SYSUTCDATETIME() ELSE ProcessedOnUtc END,
                    NextAttemptAtUtc=CASE WHEN @failure IS NULL AND ConfirmationMode=1 THEN DATEADD(second,ConfirmationTimeout,SYSUTCDATETIME())
                                          WHEN @failure IS NOT NULL AND @exhausted=0 THEN DATEADD(millisecond,@delay,SYSUTCDATETIME()) END,
                    DeadLetteredAtUtc=CASE WHEN @exhausted=1 THEN SYSUTCDATETIME() ELSE DeadLetteredAtUtc END,
                    Error=@failure, LeaseId=NULL, LeaseUntilUtc=NULL
                OUTPUT DATEDIFF_BIG(millisecond,inserted.OccurredOnUtc,SYSUTCDATETIME())
                WHERE Id=@Id AND Status=1 AND LeaseId=@lease AND LeaseUntilUtc>SYSUTCDATETIME();
                """, new { claim.Id, lease, failure, exhausted, delay = settings.Delivery.RetryDelay(claim.AttemptCount) },
                cancellationToken: ct));

            if (elapsed is long duration)
            {
                if (failure is null)
                {
                    UnifiedMessagingDiagnostics.DeliveryLatency.Record(Math.Max(duration, 0), ModuleTag);
                }
                else if (exhausted)
                {
                    UnifiedMessagingDiagnostics.DeadLetters.Add(1, ModuleTag,
                        new("kind", claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration"));
                }
                else
                {
                    UnifiedMessagingDiagnostics.Retries.Add(1, ModuleTag);
                    UnifiedMessagingDiagnostics.TransportRetries.Add(1, ModuleTag,
                        new("kind", claim.EventKind == EventKind.Confirmation ? "confirmation" : "integration"));
                }
            }
            else
            {
                OutboxStatus? status = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<OutboxStatus?>(
                    new CommandDefinition($"SELECT Status FROM {table} WHERE Id=@Id", new { claim.Id }, cancellationToken: ct));

                if (status == OutboxStatus.Confirmed)
                {
                    UnifiedMessagingDiagnostics.AcknowledgedPublishRaces.Add(1, ModuleTag);
                }
                else
                {
                    UnifiedMessagingDiagnostics.LeaseLost.Add(1, ModuleTag);
                }
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
            UnifiedMessagingDiagnostics.RecordStage(routes.Module,
                claim.EventKind == EventKind.Confirmation ? "confirmation.publish_status" : "outbox.publish_status", statusStarted);
        }
    }

    private async Task PublishAsync(OutboxWork claim, CancellationToken ct)
    {
        if (claim.SourceModule != routes.Module || claim.Id == Guid.Empty || claim.EventId == Guid.Empty)
        {
            throw new JsonException("Invalid stored outbox identity.");
        }

        JsonSerializerOptions serializer = ModuleOutboxContracts.Serializer;
        Dictionary<string, string>? headers = claim.Headers is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(claim.Headers, serializer);
        if (claim.TargetModule is string target)
        {
            if (claim.Destination != $"queue:{ModuleMessagingRoutes.Queue(ModuleMessagingRoutes.ValidateModule(target))}"
                || (claim.EventKind == EventKind.Integration && !routes.Outbound.ContainsKey((claim.Type, claim.ContractVersion)))
                || (claim.EventKind == EventKind.Confirmation && (claim.Type != ModuleMessagingRoutes.ConfirmationContract
                    || claim.ConfirmationMode != ConfirmationMode.None)))
            {
                throw new JsonException("Unregistered routed message.");
            }

            var envelope = new ModuleMessageEnvelope(claim.Id, claim.EventId, routes.Module, target, claim.Type,
                claim.ContractVersion, claim.Content, claim.ConfirmationMode, claim.CorrelationId, claim.CausationId);
            ISendEndpoint endpoint = await bus.GetSendEndpoint(new Uri(claim.Destination)).WaitAsync(ct);
            await endpoint.Send(envelope, Pipe.Execute<SendContext<ModuleMessageEnvelope>>(send => SetMetadata(send, claim, headers)), ct);
            return;
        }

        if (claim.EventKind != EventKind.Integration || claim.ConfirmationMode != ConfirmationMode.None
            || !routes.Outbound.TryGetValue((claim.Type, claim.ContractVersion), out Type? contract))
        {
            throw new JsonException("Unregistered direct publication type.");
        }

        object? body = JsonSerializer.Deserialize(claim.Content, contract, serializer);
        if (body is not IIntegrationEvent message || message.Id != claim.EventId)
        {
            throw new JsonException("Invalid stored event body.");
        }

        await bus.Publish(body, contract, Pipe.Execute<PublishContext>(send =>
        {
            SetMetadata(send, claim, headers);
            send.Headers.Set(ModuleMessagingRoutes.ContractVersionHeader, claim.ContractVersion.ToString(CultureInfo.InvariantCulture));
            send.Headers.Set(ModuleMessagingRoutes.SourceModuleHeader, claim.SourceModule);
        }), ct);
    }

    private static void SetMetadata(SendContext send, OutboxWork claim, Dictionary<string, string>? headers)
    {
        send.MessageId = claim.Id;
        send.CorrelationId = claim.CorrelationId;
        send.InitiatorId = claim.CausationId;
        if (send.TryGetPayload<RabbitMqSendContext>(out RabbitMqSendContext? rabbit) && claim.TargetModule is not null)
        {
            rabbit.Mandatory = true;
        }

        if (claim.RoutingKey is not null)
        {
            send.SetRoutingKey(claim.RoutingKey);
        }

        if (headers is not null)
        {
            foreach ((string key, string value) in headers)
            {
                if (string.Equals(key, ModuleMessagingRoutes.ContractVersionHeader, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, ModuleMessagingRoutes.SourceModuleHeader, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                send.Headers.Set(key, value);
            }
        }
    }

    private KeyValuePair<string, object?> ModuleTag => new("module", routes.Module);

    private sealed record OutboxWork(Guid Id, Guid EventId, string Type, string Content, int ContractVersion,
        EventKind EventKind, string SourceModule, string? TargetModule, string? Destination, string? RoutingKey,
        Guid? CorrelationId, Guid? CausationId, string? Headers, ConfirmationMode ConfirmationMode,
        int ConfirmationTimeout, int AttemptCount, OutboxStatus PreviousStatus);
}
#pragma warning restore S2077
