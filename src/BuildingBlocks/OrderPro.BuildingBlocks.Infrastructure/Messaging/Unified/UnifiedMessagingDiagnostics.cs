using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal static class UnifiedMessagingDiagnostics
{
    private static readonly Meter Meter = new("OrderPro.ModuleMessaging");
    private static readonly Histogram<double> StageDuration = Meter.CreateHistogram<double>("orderpro.messaging.stage.duration", "ms");
    internal static readonly Histogram<int> IdleDelay = Meter.CreateHistogram<int>("orderpro.messaging.worker.idle_delay", "ms");

    internal static void RecordStage(string module, string stage, long started) =>
        StageDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, new("module", module), new("stage", stage));
    internal static readonly Counter<long> Claims = Meter.CreateCounter<long>("orderpro.messaging.claims");
    internal static readonly Counter<long> ConfirmationRetries = Meter.CreateCounter<long>("orderpro.messaging.confirmation.retries");
    internal static readonly Counter<long> TransportRetries = Meter.CreateCounter<long>("orderpro.messaging.transport.retries");
    internal static readonly Counter<long> DeadLetters = Meter.CreateCounter<long>("orderpro.messaging.dead_letters");
    internal static readonly Counter<long> LeaseReclaims = Meter.CreateCounter<long>("orderpro.messaging.lease_reclaims");
    internal static readonly Counter<long> AcknowledgedPublishRaces = Meter.CreateCounter<long>("orderpro.messaging.confirmation.publish_races");
    internal static readonly Counter<long> LateConfirmations = Meter.CreateCounter<long>("orderpro.messaging.confirmation.late");
    internal static readonly Counter<long> InboxFailures = Meter.CreateCounter<long>("orderpro.messaging.inbox.failures");
    internal static readonly Counter<long> UnhandledDomainEvents = Meter.CreateCounter<long>("orderpro.messaging.domain.unhandled");
    internal static readonly Counter<long> Duplicates = Meter.CreateCounter<long>("orderpro.messaging.inbox.duplicates");
    internal static readonly Counter<long> LeaseLost = Meter.CreateCounter<long>("orderpro.messaging.lease_lost");
    internal static readonly Counter<long> Retries = Meter.CreateCounter<long>("orderpro.messaging.retries");
    internal static readonly Counter<long> IdempotencyReplays = Meter.CreateCounter<long>("orderpro.messaging.idempotency.replays");
    internal static readonly Counter<long> IdempotencyConflicts = Meter.CreateCounter<long>("orderpro.messaging.idempotency.conflicts");
    internal static readonly Histogram<double> InboxLatency = Meter.CreateHistogram<double>("orderpro.messaging.inbox.processing_ms", "ms");
    internal static readonly Histogram<long> DeliveryLatency = Meter.CreateHistogram<long>("orderpro.messaging.outbox.delivery_ms", "ms");
    internal static readonly Histogram<long> ConfirmationLatency = Meter.CreateHistogram<long>("orderpro.messaging.outbox.confirmation_ms", "ms");
    internal static readonly Gauge<long> InboxPending = Meter.CreateGauge<long>("orderpro.messaging.inbox.pending");
    internal static readonly Gauge<long> InboxProcessing = Meter.CreateGauge<long>("orderpro.messaging.inbox.processing");
    internal static readonly Gauge<long> InboxFailed = Meter.CreateGauge<long>("orderpro.messaging.inbox.failed");
    internal static readonly Gauge<long> OutboxPending = Meter.CreateGauge<long>("orderpro.messaging.outbox.pending");
    internal static readonly Gauge<long> OutboxAwaiting = Meter.CreateGauge<long>("orderpro.messaging.outbox.awaiting_confirmation");
    internal static readonly Gauge<int> ConfirmationOccupancy = Meter.CreateGauge<int>("orderpro.messaging.confirmation.admission_sample");
    internal static readonly Gauge<long> OutboxConfirmed = Meter.CreateGauge<long>("orderpro.messaging.outbox.confirmed");
    internal static readonly Gauge<long> OutboxFailed = Meter.CreateGauge<long>("orderpro.messaging.outbox.failed");
    internal static readonly Gauge<long> OldestPending = Meter.CreateGauge<long>("orderpro.messaging.oldest_pending_ms", "ms");
    internal static readonly Gauge<long> OldestUnconfirmed = Meter.CreateGauge<long>("orderpro.messaging.oldest_unconfirmed_ms", "ms");
}
