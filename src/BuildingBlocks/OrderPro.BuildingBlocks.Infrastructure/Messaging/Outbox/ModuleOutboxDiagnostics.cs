using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

internal static class ModuleOutboxDiagnostics
{
    internal static readonly ActivitySource Tracing = new("OrderPro.ModuleOutbox");
    internal static readonly Meter Meter = new("OrderPro.ModuleOutbox");
    internal static readonly Counter<long> Delivered = Meter.CreateCounter<long>("orderpro.outbox.delivered");
    internal static readonly Counter<long> PublishFailures = Meter.CreateCounter<long>("orderpro.outbox.publish_failures");
    internal static readonly Counter<long> Retries = Meter.CreateCounter<long>("orderpro.outbox.retries");
    internal static readonly Counter<long> Reattempts = Meter.CreateCounter<long>("orderpro.outbox.reattempts");
    internal static readonly Counter<long> ExpiredClaims = Meter.CreateCounter<long>("orderpro.outbox.lease_ownership_lost");
    internal static readonly Histogram<long> Latency = Meter.CreateHistogram<long>("orderpro.outbox.delivery_latency", "ms");
    internal static readonly Histogram<double> SqlDuration = Meter.CreateHistogram<double>("orderpro.outbox.sql.duration", "ms");
    internal static readonly Gauge<long> Pending = Meter.CreateGauge<long>("orderpro.outbox.pending");
    internal static readonly Gauge<long> Failed = Meter.CreateGauge<long>("orderpro.outbox.failed");
    internal static readonly Gauge<long> Oldest = Meter.CreateGauge<long>("orderpro.outbox.oldest_pending_age", "ms");
}
