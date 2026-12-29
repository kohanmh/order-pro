using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
internal sealed class UnifiedInboxReceiver<TDbContext, TUnitOfWork>(
    TDbContext db, TUnitOfWork unitOfWork, ModuleMessagingRoutes routes, ModuleMessagingOptions settings)
    where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
{
    internal Task ReceiveContractAsync<T>(ConsumeContext<T> context) where T : class, IIntegrationEvent
    {
        int version = 1;
        if (context.Headers.TryGetHeader(ModuleMessagingRoutes.ContractVersionHeader, out object? declaredVersion)
            && (declaredVersion is not string versionText
                || !int.TryParse(versionText, NumberStyles.None, CultureInfo.InvariantCulture, out version) || version < 1))
        {
            throw new InvalidOperationException("Invalid typed message contract version.");
        }

        string[] sources = [.. routes.Inbound.Where(route => route.Contract == typeof(T) && route.Version == version)
            .Select(route => route.Source).Distinct(StringComparer.Ordinal)];
        if (context.Headers.TryGetHeader(ModuleMessagingRoutes.SourceModuleHeader, out object? declaredSource))
        {
            sources = declaredSource is string sourceName && sources.Contains(sourceName, StringComparer.Ordinal) ? [sourceName] : [];
        }

        if (sources is not [string source])
        {
            throw new InvalidOperationException("No unambiguous typed message route for the contract version and source.");
        }

        T integrationEvent = context.Message;
        string content = JsonSerializer.Serialize(integrationEvent, ModuleOutboxContracts.Serializer);
        // Existing direct publishers can assign a different transport id on republish.
        Guid messageId = routes.PreserveLegacyTypedInbox ? integrationEvent.Id : context.MessageId ?? integrationEvent.Id;
        var envelope = new ModuleMessageEnvelope(messageId, integrationEvent.Id, source,
            routes.Module, MessageUrn.ForTypeString<T>(), version, content, ConfirmationMode.None,
            context.CorrelationId, context.InitiatorId);
        return ReceiveAsync(envelope, context.CancellationToken);
    }

    internal async Task ReceiveAsync(ModuleMessageEnvelope envelope, CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.MessageId == Guid.Empty || envelope.EventId == Guid.Empty || envelope.TargetModule != routes.Module
            || envelope.SourceModule != ModuleMessagingRoutes.ValidateModule(envelope.SourceModule)
            || envelope.ContractVersion < 1 || !Enum.IsDefined(envelope.ConfirmationMode)
            || string.IsNullOrEmpty(envelope.Content) || Encoding.UTF8.GetByteCount(envelope.Content) > settings.MaximumPayloadBytes)
        {
            throw new InvalidOperationException("Invalid routed inbox message.");
        }

        ModuleMessageEnvelope.Receipt? receipt = envelope.Contract == ModuleMessagingRoutes.ConfirmationContract
            ? ReadReceipt(envelope.Content) : null;
        string[] keys = ResolveHandlerKeys(envelope, receipt);
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{(int)envelope.ConfirmationMode}:{envelope.Content}")));
        bool fast = receipt is not null && settings.ProcessConfirmationsOnReceive;
        var moduleTag = new KeyValuePair<string, object?>("module", routes.Module);
        int attempt = 0;
        while (true)
        {
            bool commitStarted = false;
            try
            {
                await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                (OutboxStatus? recovery, MessagingConfirmation.Update? confirmation) =
                    await StoreAsync(envelope, receipt, keys, digest, fast, transaction, ct);
                commitStarted = true;
                await transaction.CommitAsync(ct);
                confirmation?.RecordCommitted(moduleTag);
                if (recovery == OutboxStatus.DeadLetter)
                {
                    UnifiedMessagingDiagnostics.DeadLetters.Add(1, moduleTag, new("kind", "confirmation"));
                }
                else if (recovery == OutboxStatus.RetryScheduled)
                {
                    UnifiedMessagingDiagnostics.ConfirmationRetries.Add(1, moduleTag, new("side", "destination"));
                }

                UnifiedMessagingDiagnostics.RecordStage(routes.Module,
                    receipt is null ? "inbox.persist" : "confirmation.receive", started);
                return;
            }
            catch (Exception exception) when (fast && !commitStarted && attempt < 2 && !ct.IsCancellationRequested
                && PersistenceExceptionClassifier.IsDeadlockVictim(exception))
            {
                // SQL rolled back the pre-commit attempt. Retain the delivery identity and discard its tracked insert.
                db.ChangeTracker.Clear();
                UnifiedMessagingDiagnostics.Retries.Add(1, moduleTag, new("kind", "confirmation_receive_sql_deadlock"));
                uint jitter = unchecked((uint)envelope.MessageId.GetHashCode()) % 20;
                await Task.Delay(TimeSpan.FromMilliseconds((20 << attempt) + jitter), ct);
                attempt++;
            }
        }
    }

    private async Task<(OutboxStatus? Recovery, MessagingConfirmation.Update? Confirmation)> StoreAsync(
        ModuleMessageEnvelope envelope, ModuleMessageEnvelope.Receipt? receipt, string[] keys, string digest,
        bool fast, IDbContextTransaction transaction, CancellationToken ct)
    {
        string inbox = MessagingSql.Table<InboxMessage>(db);
        string outbox = MessagingSql.Table<OutboxMessage>(db);
        DbConnection connection = db.Database.GetDbConnection();
        string validateOriginal = $"""
            IF @OriginalMessageId IS NOT NULL AND NOT EXISTS (
                SELECT 1 FROM {outbox} WITH (READCOMMITTEDLOCK)
                WHERE Id = @OriginalMessageId AND EventId = @EventId AND SourceModule = @Target
                    AND TargetModule = @Source AND EventKind = 1 AND ConfirmationMode = 1 AND Status IN (1,3,4,5,6)
            )
                THROW 51101, 'Confirmation does not match a sent module delivery.', 1;
            """;

        string lockInbox = $"""
            -- Lock the message identity's index range, including when the Inbox is empty.
            SELECT HandlerKey, EventId, SourceModule, PayloadHash, Type, ContractVersion, CASE WHEN PayloadHash IS NULL THEN Content END AS LegacyContent
            FROM {inbox} WITH (UPDLOCK, HOLDLOCK, FORCESEEK)
            WHERE MessageId = @MessageId AND MessageId IS NOT NULL AND HandlerKey IS NOT NULL;
            """;
        // The fast path holds Inbox identity before touching Outbox, like the receipt worker.
        string select = fast ? lockInbox + "\n" + validateOriginal : validateOriginal + "\n" + lockInbox;
        List<StoredInbox> existing = (await connection.QueryAsync<StoredInbox>(new CommandDefinition(select, new
            {
                envelope.MessageId, envelope.EventId, Source = envelope.SourceModule, Target = envelope.TargetModule,
                OriginalMessageId = receipt?.MessageId
            }, transaction.GetDbTransaction(), cancellationToken: ct))).AsList();

        if (existing.Exists(row => row.EventId != envelope.EventId || row.SourceModule != envelope.SourceModule
            || row.Type != envelope.Contract || row.ContractVersion != envelope.ContractVersion || !MatchesPayload(row, envelope, digest)))
        {
            throw new InvalidOperationException("The inbox message id is already bound to another payload or source.");
        }

        if (existing.Count != 0)
        {
            UnifiedMessagingDiagnostics.Duplicates.Add(1, new KeyValuePair<string, object?>("module", routes.Module));
        }

        MessagingConfirmation.Update? confirmation = null;
        foreach (string key in keys)
        {
            if (existing.Exists(row => row.HandlerKey == key))
            {
                continue;
            }

            // Existing rows, including a leased or expired legacy receipt, remain with the Inbox worker.
            if (fast)
            {
                confirmation = await MessagingConfirmation.ApplyAsync(db, transaction.GetDbTransaction(), receipt!, routes.Module, ct);
            }

            db.Set<InboxMessage>().Add(new InboxMessage
            {
                Id = Guid.NewGuid(),
                MessageId = envelope.MessageId,
                EventId = envelope.EventId,
                HandlerKey = key,
                Type = envelope.Contract,
                Content = envelope.Content,
                ContractVersion = envelope.ContractVersion,
                PayloadHash = digest,
                SourceModule = envelope.SourceModule,
                CorrelationId = envelope.CorrelationId,
                CausationId = envelope.CausationId,
                Status = fast ? InboxStatus.Processed : InboxStatus.Pending,
                OccurredOnUtc = confirmation?.ProcessedAtUtc ?? default,
                ProcessedOnUtc = confirmation?.ProcessedAtUtc
            });
        }

        OutboxStatus? confirmationRecovery = null;
        if (envelope.ConfirmationMode == ConfirmationMode.InboxPersisted)
        {
            long confirmationStarted = Stopwatch.GetTimestamp();
            confirmationRecovery = await StageConfirmationAsync(envelope, transaction, ct);
            UnifiedMessagingDiagnostics.RecordStage(routes.Module, "confirmation.stage", confirmationStarted);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return (confirmationRecovery, confirmation);
    }

    private string[] ResolveHandlerKeys(ModuleMessageEnvelope envelope, ModuleMessageEnvelope.Receipt? receipt)
    {
        if (receipt is not null)
        {
            if (envelope.ConfirmationMode != ConfirmationMode.None || envelope.ContractVersion != 1
                || !MessagingConfirmation.Matches<TDbContext>(receipt, envelope.MessageId, envelope.EventId, routes.Module, envelope.SourceModule))
            {
                throw new InvalidOperationException("Invalid inbox confirmation.");
            }

            return [ModuleMessagingRoutes.ConfirmationHandler];
        }

        ModuleMessagingRoutes.InboxRoute[] matches = [.. routes.Inbound.Where(route =>
            route.ContractName == envelope.Contract && route.Source == envelope.SourceModule && route.Version == envelope.ContractVersion)];
        if (matches.Length == 0)
        {
            throw new InvalidOperationException("No matching contract registration for this source.");
        }

        object? payload = JsonSerializer.Deserialize(envelope.Content, matches[0].Contract, ModuleOutboxContracts.Serializer);
        if (payload is not IIntegrationEvent integrationEvent || integrationEvent.Id != envelope.EventId)
        {
            throw new InvalidOperationException("Invalid integration message event identity.");
        }

        return [.. matches.Select(route => route.HandlerKey)];
    }

    private async Task<OutboxStatus?> StageConfirmationAsync(ModuleMessageEnvelope envelope, IDbContextTransaction transaction, CancellationToken ct)
    {
        var receipt = new ModuleMessageEnvelope.Receipt(envelope.MessageId, envelope.EventId, envelope.SourceModule,
            routes.Module, ConfirmationMode.InboxPersisted);
        Guid id = UnifiedEventPublisher<TDbContext, TDbContext>.StableDeliveryId(envelope.MessageId, routes.Module,
            envelope.SourceModule, "confirmation");
        string table = MessagingSql.Table<OutboxMessage>(db);
        byte? existing = await db.Database.GetDbConnection().QuerySingleOrDefaultAsync<byte?>(new CommandDefinition($"""
            SELECT Status FROM {table} WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id AND EventKind = 2
            """, new { id }, transaction.GetDbTransaction(), cancellationToken: ct));
        if (existing is not null)
        {
            if (existing == (byte)OutboxStatus.Published)
            {
                byte next = await db.Database.GetDbConnection().QuerySingleAsync<byte>(new CommandDefinition($"""
                    UPDATE {table}
                    SET Status = CASE WHEN ConfirmationAttemptCount < @ConfirmationRetryLimit THEN 5 ELSE 6 END,
                        AttemptCount = 0,
                        ConfirmationAttemptCount = CASE WHEN ConfirmationAttemptCount < @ConfirmationRetryLimit
                            THEN ConfirmationAttemptCount + 1 ELSE ConfirmationAttemptCount END,
                        NextAttemptAtUtc = CASE WHEN ConfirmationAttemptCount < @ConfirmationRetryLimit THEN SYSUTCDATETIME() END,
                        DeadLetteredAtUtc = CASE WHEN ConfirmationAttemptCount >= @ConfirmationRetryLimit THEN SYSUTCDATETIME()
                            ELSE DeadLetteredAtUtc END,
                        Error = CASE WHEN ConfirmationAttemptCount >= @ConfirmationRetryLimit THEN 'ConfirmationResendExhausted' END
                    OUTPUT inserted.Status
                    WHERE Id = @id AND Status = 2 AND EventKind = 2
                    """, new { id, settings.ConfirmationRetryLimit }, transaction.GetDbTransaction(), cancellationToken: ct));
                return (OutboxStatus)next;
            }

            return null;
        }

        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            Id = id,
            EventId = envelope.EventId,
            EventKind = EventKind.Confirmation,
            Type = ModuleMessagingRoutes.ConfirmationContract,
            ContractVersion = 1,
            Content = JsonSerializer.Serialize(receipt, ModuleOutboxContracts.Serializer),
            SourceModule = routes.Module,
            TargetModule = envelope.SourceModule,
            Destination = $"queue:{ModuleMessagingRoutes.Queue(envelope.SourceModule)}",
            CorrelationId = envelope.CorrelationId,
            CausationId = envelope.MessageId,
            Status = OutboxStatus.Pending
        });
        return null;
    }

    internal static ModuleMessageEnvelope.Receipt ReadReceipt(string content) =>
        JsonSerializer.Deserialize<ModuleMessageEnvelope.Receipt>(content, ModuleOutboxContracts.Serializer)
        ?? throw new JsonException("Missing inbox confirmation body.");

    private bool MatchesPayload(StoredInbox row, ModuleMessageEnvelope envelope, string digest)
    {
        if (row.PayloadHash is not null)
        {
            return row.PayloadHash == digest;
        }

        if (!routes.PreserveLegacyTypedInbox || row.LegacyContent is null || envelope.ConfirmationMode != ConfirmationMode.None)
        {
            return false;
        }

        Type? contract = routes.Inbound.FirstOrDefault(route => route.HandlerKey == row.HandlerKey
            && route.ContractName == row.Type && route.Version == row.ContractVersion && route.Source == row.SourceModule)?.Contract;
        if (contract is null)
        {
            return false;
        }

        object? previous = JsonSerializer.Deserialize(row.LegacyContent, contract, ModuleOutboxContracts.Serializer);
        object? incoming = JsonSerializer.Deserialize(envelope.Content, contract, ModuleOutboxContracts.Serializer);
        return previous is IIntegrationEvent oldEvent && oldEvent.Id == row.EventId
            && incoming is IIntegrationEvent newEvent && newEvent.Id == row.EventId
            && JsonSerializer.Serialize(previous, contract, ModuleOutboxContracts.Serializer)
                == JsonSerializer.Serialize(incoming, contract, ModuleOutboxContracts.Serializer);
    }

    private sealed record StoredInbox(string HandlerKey, Guid EventId, string SourceModule, string? PayloadHash, string Type, int ContractVersion, string? LegacyContent);
}
#pragma warning restore S2077
