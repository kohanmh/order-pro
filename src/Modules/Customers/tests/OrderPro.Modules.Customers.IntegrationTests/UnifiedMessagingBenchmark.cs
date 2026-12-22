using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text.Json;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static ModuleMessagingOptions? BenchmarkEnvelopeOptions()
    {
        int concurrency = ReadBenchmarkSetting("ORDERPRO_UNIFIED_RECEIVE_LIMIT", 0);
        return concurrency == 0 ? null : new ModuleMessagingOptions
        {
            EnvelopeConcurrentMessageLimit = concurrency,
            EnvelopePrefetchCount = 2 * concurrency
        };
    }

    private static async Task MeasureUnifiedBatchAsync(ServiceProvider provider, MessagingTestDb<UnifiedSource> db, CancellationToken ct)
    {
        int count = ReadBenchmarkSetting("ORDERPRO_UNIFIED_BATCH", 0);
        if (count == 0)
        {
            return;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(50));
        ct = deadline.Token;
        int workers = ReadBenchmarkSetting("ORDERPRO_UNIFIED_WORKERS", 1);
        int destinationWorkers = ReadBenchmarkSetting("ORDERPRO_UNIFIED_DEST_WORKERS", 1);
        int sourceInbox = ReadBenchmarkSetting("ORDERPRO_UNIFIED_SOURCE_INBOX", 1);
        int destinationInbox = ReadBenchmarkSetting("ORDERPRO_UNIFIED_DEST_INBOX", 1);
        int receiveLimit = ReadBenchmarkSetting("ORDERPRO_UNIFIED_RECEIVE_LIMIT", 0);
        int destinations = ReadBenchmarkSetting("ORDERPRO_UNIFIED_DESTINATIONS", 1);
        string[] targets = destinations == 1 ? ["south"] : ["north", "south"];
        var mode = (ConfirmationMode)ReadBenchmarkSetting("ORDERPRO_UNIFIED_CONFIRM", 0);
        int finalState = mode == ConfirmationMode.None ? 2 : 4;
        int deliveries = count * targets.Length;
        string path = Environment.GetEnvironmentVariable("ORDERPRO_UNIFIED_RESULTS")!;
        DateTime started = await db.Database.SqlQueryRaw<DateTime>("SELECT SYSUTCDATETIME() AS [Value]").SingleAsync(ct);
        BenchmarkSqlCounters before = await ReadBenchmarkSqlAsync(db, ct);
        using var process = Process.GetCurrentProcess();
        TimeSpan cpuBefore = process.TotalProcessorTime;
        long allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        int[] collectionsBefore = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
        var timer = Stopwatch.StartNew();
        var published = new BenchmarkPublishObserver(deliveries, timer);
        ConnectHandle observer = provider.GetRequiredService<IBus>().ConnectSendObserver(published);
        using var samples = new StageSamples();
        using var databaseSamples = new DatabaseSamples();
        double stagingSeconds;
        try
        {
            var options = new EventDeliveryOptions { ConfirmationMode = mode, TargetModules = targets };
            for (int offset = 0; offset < count; offset += 250)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                ITransactionalEventPublisher<UnifiedSource> publisher = scope.ServiceProvider
                    .GetRequiredService<ITransactionalEventPublisher<UnifiedSource>>();
                for (int index = offset; index < Math.Min(count, offset + 250); index++)
                {
                    var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                    published.Track(probe.Id);
                    await publisher.PublishAsync(probe, options, ct);
                }

                await scope.ServiceProvider.GetRequiredService<IUnifiedUnitOfWork<UnifiedSource>>().SaveChangesAsync(ct);
            }

            stagingSeconds = timer.Elapsed.TotalSeconds;
            await published.Completed.Task.WaitAsync(ct);
            await WaitForBenchmarkDeliveryAsync(db, started, finalState, deliveries, ct);
        }
        finally
        {
            observer.Disconnect();
        }

        double publicationSeconds = await published.Completed.Task;
        double seconds = timer.Elapsed.TotalSeconds;
        double cpuSeconds = (process.TotalProcessorTime - cpuBefore).TotalSeconds;
        long allocatedBytes = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        int[] gcCollections = [.. collectionsBefore.Select((beforeCount, generation) => GC.CollectionCount(generation) - beforeCount)];
        BenchmarkSqlCounters after = await ReadBenchmarkSqlAsync(db, ct);
        object? sqlTransactionDuration = databaseSamples.SummarizeTransactions();
        object sqlConnectionStatistics = databaseSamples.SummarizeConnections();
        double[] duration = [.. await db.Database.SqlQuery<double>($"""
            SELECT CONVERT(float,DATEDIFF_BIG(millisecond,OccurredOnUtc,COALESCE(ConfirmedAtUtc,PublishedAtUtc))) AS [Value]
            FROM UnifiedSource.OutboxMessages WHERE OccurredOnUtc>={started} AND EventKind=1 AND Status={finalState}
            """).ToListAsync(ct)];
        Array.Sort(duration);
        int retries = await db.Database.SqlQuery<int>($"""
            SELECT COALESCE(SUM(ConfirmationAttemptCount),0) AS [Value] FROM UnifiedSource.OutboxMessages
            WHERE OccurredOnUtc>={started} AND EventKind=1
            """).SingleAsync(ct);

        // A durable receipt can precede the business handler. Verify the cohort's business effects separately.
        int effects = 0;
        await WaitUntilUnifiedAsync(async () =>
        {
            effects = await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM (
                    SELECT delivery.EventId
                    FROM UnifiedSource.OutboxMessages delivery
                    INNER JOIN UnifiedSouth.UnifiedEffect effect ON effect.Id=delivery.EventId
                    WHERE delivery.OccurredOnUtc>={started} AND delivery.EventKind=1 AND delivery.TargetModule=N'south'
                    UNION ALL
                    SELECT delivery.EventId
                    FROM UnifiedSource.OutboxMessages delivery
                    INNER JOIN UnifiedNorth.UnifiedEffect effect ON effect.Id=delivery.EventId
                    WHERE delivery.OccurredOnUtc>={started} AND delivery.EventKind=1 AND delivery.TargetModule=N'north'
                ) effects
                """).SingleAsync(ct);
            Assert.InRange(effects, 0, deliveries);
            return effects == deliveries;
        }, ct);
        double businessCompletionSeconds = timer.Elapsed.TotalSeconds;

        await File.AppendAllLinesAsync(path, [JsonSerializer.Serialize(new
        {
            count, deliveries, workers, destinationWorkers, destinations, sourceInbox, destinationInbox, receiveLimit,
            mode = mode.ToString(), stagingSeconds,
            sourcePublicationSeconds = publicationSeconds,
            sourceDeliveriesPerSecond = deliveries / publicationSeconds,
            completionSeconds = seconds, eventsPerSecond = count / seconds, deliveriesPerSecond = deliveries / seconds,
            terminalDeliveries = duration.Length, effects, businessCompletionSeconds,
            averageLatencyMs = duration.Average(),
            p50 = Percentile(duration, 0.50), p95 = Percentile(duration, 0.95), p99 = Percentile(duration, 0.99),
            cpuSeconds, allocatedBytes, gcCollections, workingSetMiB = process.WorkingSet64 / 1048576d, retries,
            sqlExecutions = after.Executions - before.Executions, sqlReads = after.LogicalReads - before.LogicalReads,
            sqlPhysicalReads = after.PhysicalReads - before.PhysicalReads,
            sqlElapsedMs = (after.ElapsedMicroseconds - before.ElapsedMicroseconds) / 1000d,
            sqlQueryCpuMs = (after.WorkerMicroseconds - before.WorkerMicroseconds) / 1000d,
            sqlLockWaitMs = after.LockWaitMilliseconds - before.LockWaitMilliseconds,
            sqlTransactions = after.Transactions - before.Transactions,
            efTransactionDurationMs = sqlTransactionDuration,
            sqlConnectionStatistics,
            stages = samples.Summarize()
        })], ct);
    }

    private static async Task WaitForBenchmarkDeliveryAsync(MessagingTestDb<UnifiedSource> db, DateTime started,
        int finalState, int deliveries, CancellationToken ct)
    {
        // Keep the measurement query out of the writers' lock order. Skipping a live lock can only delay completion.
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL READ COMMITTED;", ct);
            await WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WITH (READPAST, READCOMMITTEDLOCK)
                WHERE OccurredOnUtc>={started} AND EventKind=1 AND Status={finalState}
                """).SingleAsync(ct) == deliveries, ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static Task<BenchmarkSqlCounters> ReadBenchmarkSqlAsync(MessagingTestDb<UnifiedSource> db, CancellationToken ct) =>
        db.Database.SqlQueryRaw<BenchmarkSqlCounters>("""
            SELECT COALESCE(SUM(q.execution_count),0) AS Executions, COALESCE(SUM(q.total_logical_reads),0) AS LogicalReads,
                COALESCE(SUM(q.total_worker_time),0) AS WorkerMicroseconds,
                COALESCE(SUM(q.total_physical_reads),0) AS PhysicalReads,
                COALESCE(SUM(q.total_elapsed_time),0) AS ElapsedMicroseconds,
                COALESCE((SELECT SUM(row_lock_wait_in_ms + page_lock_wait_in_ms)
                    FROM sys.dm_db_index_operational_stats(DB_ID(),NULL,NULL,NULL)),0) AS LockWaitMilliseconds,
                COALESCE((SELECT cntr_value FROM sys.dm_os_performance_counters WHERE counter_name=N'Transactions/sec'
                    AND instance_name=DB_NAME() AND object_name LIKE N'%:Databases'),0) AS Transactions
            FROM sys.dm_exec_query_stats q
            CROSS APPLY sys.dm_exec_plan_attributes(q.plan_handle) p
            WHERE p.attribute=N'dbid' AND TRY_CONVERT(int,p.value)=DB_ID()
            """).SingleAsync(ct);

    private static double Percentile(double[] ordered, double fraction) =>
        ordered[(int)Math.Ceiling(ordered.Length * fraction) - 1];

    private sealed record BenchmarkSqlCounters(long Executions, long LogicalReads, long WorkerMicroseconds,
        long PhysicalReads, long ElapsedMicroseconds, long LockWaitMilliseconds, long Transactions);

    private sealed class DatabaseSamples : IObserver<DiagnosticListener>,
        IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly ConcurrentBag<IDisposable> subscriptions = [];
        private readonly ConcurrentDictionary<Guid, long> starts = new();
        private readonly ConcurrentQueue<double> completed = new();
        private readonly ConcurrentQueue<double> connectionOpenTimes = new();
        private readonly ConcurrentDictionary<SqlConnection, byte> measuredConnections = new();
        private long roundTrips;
        private readonly IDisposable subscription;

        public DatabaseSamples() => subscription = DiagnosticListener.AllListeners.Subscribe(this);

        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == "Microsoft.EntityFrameworkCore")
            {
                subscriptions.Add(listener.Subscribe(this, static name =>
                    name == RelationalEventId.TransactionStarted.Name || name == RelationalEventId.TransactionCommitted.Name
                    || name == RelationalEventId.TransactionDisposed.Name || name == RelationalEventId.ConnectionOpened.Name
                    || name == RelationalEventId.ConnectionClosing.Name));
            }
        }

        public void OnNext(KeyValuePair<string, object?> item)
        {
            if (item.Value is ConnectionEventData { Connection: SqlConnection connection })
            {
                if (item.Key == RelationalEventId.ConnectionOpened.Name && item.Value is ConnectionEndEventData opened)
                {
                    connectionOpenTimes.Enqueue(opened.Duration.TotalMilliseconds);
                    connection.StatisticsEnabled = true;
                    connection.ResetStatistics();
                    measuredConnections.TryAdd(connection, 0);
                }
                else if (item.Key == RelationalEventId.ConnectionClosing.Name && measuredConnections.TryRemove(connection, out _))
                {
                    if (connection.RetrieveStatistics()["ServerRoundtrips"] is long trips)
                    {
                        Interlocked.Add(ref roundTrips, trips);
                    }

                    connection.StatisticsEnabled = false;
                }

                return;
            }

            if (item.Value is not TransactionEventData transaction)
            {
                return;
            }

            if (item.Key == RelationalEventId.TransactionStarted.Name)
            {
                starts.TryAdd(transaction.TransactionId, Stopwatch.GetTimestamp());
            }
            else if (starts.TryRemove(transaction.TransactionId, out long started)
                && item.Key == RelationalEventId.TransactionCommitted.Name)
            {
                completed.Enqueue(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }

        public void OnError(Exception error) { }
        public void OnCompleted() { }

        internal object? SummarizeTransactions()
        {
            double[] values = completed.ToArray();
            Array.Sort(values);
            return values.Length == 0 ? null : new
            {
                count = values.Length, average = values.Average(),
                p95 = Percentile(values, 0.95), p99 = Percentile(values, 0.99)
            };
        }

        internal object SummarizeConnections()
        {
            double[] values = connectionOpenTimes.ToArray();
            Array.Sort(values);
            return new
            {
                opened = values.Length, serverRoundTrips = Interlocked.Read(ref roundTrips),
                openAverageMs = values.Length == 0 ? 0 : values.Average(),
                openP95Ms = values.Length == 0 ? 0 : Percentile(values, 0.95),
                inFlight = measuredConnections.Count
            };
        }

        public void Dispose()
        {
            subscription.Dispose();
            foreach (IDisposable listener in subscriptions)
            {
                listener.Dispose();
            }
        }
    }

    private sealed class BenchmarkPublishObserver(int expected, Stopwatch timer) : ISendObserver
    {
        private readonly ConcurrentDictionary<Guid, byte> events = new();
        private readonly ConcurrentDictionary<Guid, byte> messages = new();
        private int publishedCount;

        internal TaskCompletionSource<double> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal void Track(Guid eventId) => events.TryAdd(eventId, 0);

        public Task PreSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;

        public Task PostSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope { SourceModule: "source" } envelope
                && events.ContainsKey(envelope.EventId) && messages.TryAdd(envelope.MessageId, 0)
                && Interlocked.Increment(ref publishedCount) == expected)
            {
                Completed.TrySetResult(timer.Elapsed.TotalSeconds);
            }

            return Task.CompletedTask;
        }

        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private sealed class StageSamples : IDisposable
    {
        private readonly MeterListener listener = new();
        private readonly ConcurrentDictionary<string, ConcurrentQueue<double>> measurements = new(StringComparer.Ordinal);

        internal StageSamples()
        {
            listener.InstrumentPublished = static (instrument, target) =>
            {
                if (instrument.Meter.Name == "OrderPro.ModuleMessaging" &&
                    instrument.Name is "orderpro.messaging.stage.duration" or "orderpro.messaging.worker.idle_delay")
                {
                    target.EnableMeasurementEvents(instrument);
                }
            };
            listener.SetMeasurementEventCallback<double>((_, value, tags, _) => Record(value, tags));
            listener.SetMeasurementEventCallback<int>((_, value, tags, _) => Record(value, tags));
            listener.Start();
        }

        internal object[] Summarize() =>
            [.. measurements.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry =>
            {
                double[] values = [.. entry.Value];
                Array.Sort(values);
                return new { stage = entry.Key, count = values.Length, totalMs = values.Sum(),
                    p50 = Percentile(values, 0.50), p95 = Percentile(values, 0.95), p99 = Percentile(values, 0.99) };
            })];

        private void Record(double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            string? module = null;
            string? stage = null;
            foreach (KeyValuePair<string, object?> tag in tags)
            {
                if (tag.Key == "module")
                {
                    module = tag.Value as string;
                }
                else if (tag.Key == "stage")
                {
                    stage = tag.Value as string;
                }
                else if (tag.Key == "lane")
                {
                    stage = "idle." + tag.Value;
                }
            }

            measurements.GetOrAdd(module + "." + stage, static _ => new()).Enqueue(value);
        }

        public void Dispose() => listener.Dispose();
    }
}
