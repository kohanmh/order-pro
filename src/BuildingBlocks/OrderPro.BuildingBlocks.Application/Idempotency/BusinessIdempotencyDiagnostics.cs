using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Same meter subscribed by ModuleMessagingTelemetry, distinct execution-level instruments from store metrics.
internal static class BusinessIdempotencyDiagnostics
{
    private static readonly Meter Meter = new("OrderPro.ModuleMessaging");
    private static readonly Counter<long> Outcomes = Meter.CreateCounter<long>("orderpro.idempotency.execution.outcomes");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("orderpro.idempotency.execution.duration", "ms");

    private static readonly Histogram<double> PreparationDuration = Meter.CreateHistogram<double>("orderpro.idempotency.preparation.duration", "ms");
    internal static void RecordPreparationDuration(string module, long started) => PreparationDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, new KeyValuePair<string, object?>("module", module));

    internal static void Record(string module, string outcome) => Outcomes.Add(1, new("module", module), new("outcome", outcome));
    internal static void RecordDuration(string module, long started) => Duration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, new KeyValuePair<string, object?>("module", module));
}
