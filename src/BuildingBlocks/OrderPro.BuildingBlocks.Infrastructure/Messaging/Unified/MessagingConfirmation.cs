using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// The table identifier is quoted from the owning EF model.
#pragma warning disable S2077
internal static class MessagingConfirmation
{
    internal static bool Matches<TDbContext>(ModuleMessageEnvelope.Receipt receipt, Guid? messageId, Guid? eventId,
        string originalSource, string? destination) where TDbContext : DbContext =>
        receipt.Mode == ConfirmationMode.InboxPersisted && receipt.EventId == eventId && receipt.MessageId != Guid.Empty
        && receipt.OriginalSource == originalSource && receipt.Destination == destination
        && messageId == UnifiedEventPublisher<TDbContext, TDbContext>.StableDeliveryId(
            receipt.MessageId, receipt.Destination, receipt.OriginalSource, "confirmation");

    internal static async Task<Update> ApplyAsync(DbContext db, DbTransaction transaction,
        ModuleMessageEnvelope.Receipt receipt, string module, CancellationToken ct)
    {
        string outbox = MessagingSql.Table<OutboxMessage>(db);
        long started = Stopwatch.GetTimestamp();
        DbConnection connection = transaction.Connection!;
        Update? update = await connection.QuerySingleOrDefaultAsync<Update>(new CommandDefinition($"""
            UPDATE {outbox}
            SET Status=4, ConfirmedAtUtc=SYSUTCDATETIME(), NextAttemptAtUtc=NULL,
                LeaseId=NULL, LeaseUntilUtc=NULL, Error=NULL
            OUTPUT DATEDIFF_BIG(millisecond,inserted.OccurredOnUtc,inserted.ConfirmedAtUtc) AS Milliseconds,
                CONVERT(bit,CASE WHEN deleted.Status=6 OR deleted.DeadLetteredAtUtc IS NOT NULL THEN 1 ELSE 0 END) AS WasDeadLetter,
                inserted.ConfirmedAtUtc AS ProcessedAtUtc
            WHERE Id=@MessageId AND EventId=@EventId AND SourceModule=@OriginalSource AND TargetModule=@Destination
              AND EventKind=1 AND ConfirmationMode=1 AND Status IN (1,3,5,6);
            """, receipt, transaction, cancellationToken: ct));
        UnifiedMessagingDiagnostics.RecordStage(module, "confirmation.outbox_update", started);
        if (update is not null)
        {
            return update;
        }

        DateTime? alreadyConfirmedAt = await connection.QuerySingleOrDefaultAsync<DateTime?>(new CommandDefinition($"""
            SELECT SYSUTCDATETIME() FROM {outbox} WHERE Id=@MessageId AND EventId=@EventId
                AND SourceModule=@OriginalSource AND TargetModule=@Destination AND EventKind=1 AND ConfirmationMode=1 AND Status=4;
            """, receipt, transaction, cancellationToken: ct));
        return alreadyConfirmedAt is DateTime processedAt
            ? new Update(null, false, processedAt)
            : throw new JsonException("Confirmation does not match an original module delivery.");
    }

    internal sealed record Update(long? Milliseconds, bool WasDeadLetter, DateTime ProcessedAtUtc)
    {
        internal void RecordCommitted(KeyValuePair<string, object?> moduleTag)
        {
            if (Milliseconds is long latency)
            {
                UnifiedMessagingDiagnostics.ConfirmationLatency.Record(Math.Max(latency, 0), moduleTag);
            }

            if (WasDeadLetter)
            {
                UnifiedMessagingDiagnostics.LateConfirmations.Add(1, moduleTag);
            }
        }
    }
}
#pragma warning restore S2077
