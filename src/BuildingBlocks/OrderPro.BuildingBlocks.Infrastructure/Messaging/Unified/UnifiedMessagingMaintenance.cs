using System.Data.Common;
using Dapper;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Table identifiers come from the owning EF model and are quoted by the provider.
#pragma warning disable S2077
internal sealed class UnifiedMessagingMaintenance<TDbContext>(
    TDbContext db, ModuleMessagingRoutes routes, ModuleMessagingOptions settings) where TDbContext : DbContext
{
    internal async Task RunAsync(CancellationToken ct)
    {
        string inbox = MessagingSql.Table<InboxMessage>(db);
        string outbox = MessagingSql.Table<OutboxMessage>(db);
        string receipts = MessagingSql.Table<IdempotencyRecord>(db);

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            DbConnection connection = db.Database.GetDbConnection();
            var parameters = new
            {
                settings.Delivery.BatchSize,
                settings.Delivery.MaxAttempts,
                settings.ConfirmationRetryLimit,
                settings.Delivery.DeliveredRetentionHours,
                routes.PreserveLegacyTypedInbox, ModuleMessagingRoutes.ConfirmationHandler
            };
            const string exhaustedDelivery = """
                Status IN (0,1,3,5) AND (AttemptCount>=@MaxAttempts
                    OR (Status=3 AND ConfirmationAttemptCount>=@ConfirmationRetryLimit AND NextAttemptAtUtc<=SYSUTCDATETIME()))
                    AND (LeaseUntilUtc IS NULL OR LeaseUntilUtc<=SYSUTCDATETIME())
                """;
            const string retainedDelivery = """
                (Status=2 AND ProcessedOnUtc<@retentionCutoff) OR (Status=4 AND ConfirmedAtUtc<@retentionCutoff)
                """;
            // Avoid taking update/range locks for empty maintenance passes on the
            // batch path. A committed candidate is only a hint to run the original
            // guarded DML, which still rechecks eligibility and receipt ownership.
            bool usesBatch = settings.ClaimBatchSize > 1
                || (settings.ConfirmationReceiptBatchSize > 1 && settings.ConfirmationOutboxPriorityBurst > 0);
            string checkExhausted = usesBatch
                ? $"IF EXISTS (SELECT 1 FROM {outbox} WITH (READCOMMITTEDLOCK) WHERE {exhaustedDelivery})"
                : "";
            string checkRetained = usesBatch
                ? $"IF EXISTS (SELECT 1 FROM {outbox} WITH (READCOMMITTEDLOCK) WHERE {retainedDelivery})"
                : "";
            MaintenanceDeadLetters deadLetters = await connection.QuerySingleAsync<MaintenanceDeadLetters>(new CommandDefinition($"""
                DECLARE @inboxDead int, @outboxDead int=0;
                UPDATE TOP(@BatchSize) {inbox}
                    SET Status=4, DeadLetteredAtUtc=SYSUTCDATETIME(), Error='LeaseExhausted', LeaseId=NULL, LeaseUntilUtc=NULL
                    WHERE Status IN (0,1,2) AND AttemptCount>=@MaxAttempts
                        AND (LeaseUntilUtc IS NULL OR LeaseUntilUtc<=SYSUTCDATETIME());
                SET @inboxDead=@@ROWCOUNT;
                {checkExhausted}
                BEGIN
                    UPDATE TOP(@BatchSize) {outbox}
                        SET Status=6, DeadLetteredAtUtc=SYSUTCDATETIME(), Error='DeliveryExhausted', LeaseId=NULL, LeaseUntilUtc=NULL
                        WHERE {exhaustedDelivery};
                    SET @outboxDead=@@ROWCOUNT;
                END;
                DECLARE @retentionCutoff datetime2=DATEADD(hour,-@DeliveredRetentionHours,SYSUTCDATETIME());
                -- With no old Inbox rows, do not run the anti-join. Its plan can lock Outbox
                -- before Inbox, the reverse of the confirmation transaction.
                IF EXISTS (SELECT 1 FROM {inbox} WITH (READCOMMITTEDLOCK)
                    WHERE Status=3 AND ProcessedOnUtc<@retentionCutoff
                      AND (@PreserveLegacyTypedInbox=0 OR HandlerKey=@ConfirmationHandler))
                BEGIN
                    DELETE TOP(@BatchSize) accepted FROM {inbox} accepted
                        WHERE accepted.Status=3 AND accepted.ProcessedOnUtc<@retentionCutoff
                          AND (@PreserveLegacyTypedInbox=0 OR accepted.HandlerKey=@ConfirmationHandler)
                          AND NOT EXISTS (SELECT 1 FROM {outbox} receipt
                              WHERE receipt.EventKind=2 AND receipt.CausationId=accepted.MessageId AND receipt.Status<>2);
                END;
                {checkRetained}
                BEGIN
                    DELETE TOP(@BatchSize) delivery FROM {outbox} delivery
                        WHERE (delivery.Status=2 AND delivery.ProcessedOnUtc<@retentionCutoff
                               AND (ISNULL(delivery.EventKind,0)<>2 OR NOT EXISTS (
                                   SELECT 1 FROM {inbox} accepted WHERE accepted.MessageId=delivery.CausationId)))
                           OR (delivery.Status=4 AND delivery.ConfirmedAtUtc<@retentionCutoff);
                END;
                DELETE TOP(@BatchSize) FROM {receipts}
                    WHERE CompletedAtUtc IS NOT NULL AND ExpiresAtUtc<=SYSUTCDATETIME();
                SELECT @inboxDead AS Inbox, @outboxDead AS Outbox;
                """, parameters, cancellationToken: ct));
            var tag = new KeyValuePair<string, object?>("module", routes.Module);
            if (deadLetters.Inbox > 0)
            {
                UnifiedMessagingDiagnostics.DeadLetters.Add(deadLetters.Inbox, tag, new("kind", "inbox_exhausted"));
            }
            if (deadLetters.Outbox > 0)
            {
                UnifiedMessagingDiagnostics.DeadLetters.Add(deadLetters.Outbox, tag, new("kind", "outbox_exhausted"));
            }
            QueueMetrics counts = await connection.QuerySingleAsync<QueueMetrics>(new CommandDefinition($"""
                -- A pooled session may retain Serializable from Inbox processing. These gauges
                -- need committed counts, not range locks held across all the counts in this SELECT.
                SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

                SELECT
                    (SELECT COUNT_BIG(*) FROM {inbox} WHERE Status IN (0,2)) AS InboxPending,
                    (SELECT COUNT_BIG(*) FROM {inbox} WHERE Status=1) AS InboxProcessing,
                    (SELECT COUNT_BIG(*) FROM {inbox} WHERE Status=4) AS InboxFailed,
                    (SELECT COUNT_BIG(*) FROM {outbox} WHERE Status IN (0,1,5)) AS OutboxPending,
                    (SELECT COUNT_BIG(*) FROM {outbox} WHERE Status=3) AS Awaiting,
                    (SELECT COUNT_BIG(*) FROM {outbox} WHERE Status=4) AS Confirmed,
                    (SELECT COUNT_BIG(*) FROM {outbox} WHERE Status=6) AS OutboxFailed,
                    (SELECT COALESCE(DATEDIFF_BIG(millisecond,MIN(OccurredOnUtc),SYSUTCDATETIME()),0)
                        FROM {outbox} WHERE Status IN (0,1,5)) AS OldestPending,
                    (SELECT COALESCE(DATEDIFF_BIG(millisecond,MIN(OccurredOnUtc),SYSUTCDATETIME()),0)
                        FROM {outbox} WHERE Status=3) AS OldestUnconfirmed;
                """, cancellationToken: ct));
            UnifiedMessagingDiagnostics.InboxPending.Record(counts.InboxPending, tag);
            UnifiedMessagingDiagnostics.InboxProcessing.Record(counts.InboxProcessing, tag);
            UnifiedMessagingDiagnostics.InboxFailed.Record(counts.InboxFailed, tag);
            UnifiedMessagingDiagnostics.OutboxPending.Record(counts.OutboxPending, tag);
            UnifiedMessagingDiagnostics.OutboxAwaiting.Record(counts.Awaiting, tag);
            UnifiedMessagingDiagnostics.OutboxConfirmed.Record(counts.Confirmed, tag);
            UnifiedMessagingDiagnostics.OutboxFailed.Record(counts.OutboxFailed, tag);
            UnifiedMessagingDiagnostics.OldestPending.Record(Math.Max(0, counts.OldestPending), tag);
            UnifiedMessagingDiagnostics.OldestUnconfirmed.Record(Math.Max(0, counts.OldestUnconfirmed), tag);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private sealed record MaintenanceDeadLetters(int Inbox, int Outbox);

    private sealed record QueueMetrics(long InboxPending, long InboxProcessing, long InboxFailed, long OutboxPending,
        long Awaiting, long Confirmed, long OutboxFailed, long OldestPending, long OldestUnconfirmed);
}
#pragma warning restore S2077
