using System.Diagnostics.Metrics;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

internal static class ModuleInboxDiagnostics
{
    private static readonly Meter Meter = new("OrderPro.ModuleInbox");
    internal static readonly Counter<long> Redeliveries = Meter.CreateCounter<long>("orderpro.inbox.handler_redeliveries");
    internal static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("orderpro.inbox.processing_latency", "ms");
    internal static readonly Histogram<double> LegacyDuration = Meter.CreateHistogram<double>("orderpro.legacy.processing_latency", "ms");
    internal static readonly Counter<long> LegacyFailures = Meter.CreateCounter<long>("orderpro.legacy.failures");
}
