using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using Dapper;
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
        using var databaseSamples = new DatabaseSamples(db.Database.GetDbConnection().Database);
        double stagingSeconds;
        BenchmarkCompletion completion;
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
            completion = await WaitForBenchmarkCompletionAsync(
                db.Database.GetConnectionString()!, started, finalState, count, targets, timer, ct);
            if (completion.DeadLetters == 0 && completion.Ordinary.DeadLetters == 0 && completion.ReceiptOutbox.DeadLetters == 0)
            {
                await published.Completed.Task.WaitAsync(ct);
            }
        }
        finally
        {
            observer.Disconnect();
        }

        double? publicationSeconds = published.Completed.Task.IsCompletedSuccessfully ? await published.Completed.Task : null;
        double seconds = completion.DeliverySeconds;
        double cpuSeconds = (process.TotalProcessorTime - cpuBefore).TotalSeconds;
        long allocatedBytes = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        int[] gcCollections = [.. collectionsBefore.Select((beforeCount, generation) => GC.CollectionCount(generation) - beforeCount)];
        DateTime benchmarkEndedUtc = started.Add(timer.Elapsed);
        samples.Dispose();
        databaseSamples.Dispose();
        BenchmarkSqlCounters after = await ReadBenchmarkSqlAsync(db, ct);
        object? sqlTransactionDuration = databaseSamples.SummarizeTransactions();
        object sqlConnectionStatistics = databaseSamples.SummarizeConnections();
        double[] duration = [.. await db.Database.SqlQuery<double>($"""
            SELECT CONVERT(float,DATEDIFF_BIG(millisecond,OccurredOnUtc,COALESCE(ConfirmedAtUtc,PublishedAtUtc))) AS [Value]
            FROM UnifiedSource.OutboxMessages WHERE OccurredOnUtc>={started} AND EventKind=1 AND Status={finalState}
                AND (TargetModule=N'south' OR ({destinations}=2 AND TargetModule=N'north'))
            """).ToListAsync(ct)];
        Array.Sort(duration);
        OrdinaryOutboxTiming[] ordinaryTiming = await ReadOrdinaryOutboxTimingAsync(db.Database.GetConnectionString()!, started, targets, ct);
        double[] ordinaryLatency = [.. ordinaryTiming.Select(row => row.Milliseconds).Order()];
        double[] ordinaryEndToEnd = [.. ordinaryTiming.Select(row => row.EndToEndMilliseconds).Order()];
        int retries = await db.Database.SqlQuery<int>($"""
            SELECT COALESCE(SUM(ConfirmationAttemptCount),0) AS [Value] FROM UnifiedSource.OutboxMessages
            WHERE OccurredOnUtc>={started} AND EventKind=1
                AND (TargetModule=N'south' OR ({destinations}=2 AND TargetModule=N'north'))
            """).SingleAsync(ct);

        object[] confirmationQueue = mode == ConfirmationMode.InboxPersisted
            ? await ReadConfirmationStagesAsync(db.Database.GetConnectionString()!, started, targets, ct)
            : [];
        bool fastConfirmation = ReadBenchmarkSetting("ORDERPRO_UNIFIED_FAST_CONFIRMATION", 0) == 1;
        ConfirmationAudit? confirmationAudit = mode == ConfirmationMode.InboxPersisted
            ? await db.Database.SqlQuery<ConfirmationAudit>($"""
                SELECT COUNT(*) AS Recorded,
                    COALESCE(SUM(CASE WHEN receipt.Status=3 AND receipt.ProcessedOnUtc IS NOT NULL THEN 1 ELSE 0 END),0) AS Finalized,
                    COALESCE(SUM(receipt.AttemptCount),0) AS WorkerClaims
                FROM UnifiedSource.InboxMessages receipt
                JOIN UnifiedSource.OutboxMessages delivery ON delivery.Id=receipt.CausationId AND delivery.EventId=receipt.EventId
                    AND delivery.TargetModule=receipt.SourceModule
                WHERE delivery.OccurredOnUtc>={started} AND delivery.EventKind=1
                    AND (delivery.TargetModule=N'south' OR ({destinations}=2 AND delivery.TargetModule=N'north'))
                    AND receipt.HandlerKey=N'orderpro.inbox-persisted'
                """).SingleAsync(ct)
            : null;
        long cachedAdmissionExecutions = after.AdmissionExecutions - before.AdmissionExecutions;
        // A plan can be evicted during the run, including a warm-up plan included in "before".
        // Do not publish a cache delta as an admission total when it disagrees with completed samples.
        bool admissionCacheComplete = cachedAdmissionExecutions == samples.AdmissionSamples
            && after.AdmissionReads >= before.AdmissionReads
            && after.AdmissionElapsedMicroseconds >= before.AdmissionElapsedMicroseconds;
        await File.AppendAllLinesAsync(path, [JsonSerializer.Serialize(new
        {
            count, deliveries, workers, destinationWorkers, destinations, sourceInbox, destinationInbox, receiveLimit,
            claimBatchSize = ReadBenchmarkSetting("ORDERPRO_UNIFIED_CLAIM_SIZE", 1),
            destinationInboxClaimBatchSize = ReadBenchmarkSetting("ORDERPRO_UNIFIED_DEST_INBOX_CLAIM_SIZE",
                ReadBenchmarkSetting("ORDERPRO_UNIFIED_CLAIM_SIZE", 1)),
            confirmationReceiptBatchSize = ReadBenchmarkSetting("ORDERPRO_UNIFIED_RECEIPT_BATCH_SIZE", 1),
            fastConfirmation, confirmationAudit,
            benchmarkStartedUtc = started, benchmarkEndedUtc,
            mode = mode.ToString(), stagingSeconds,
            sourcePublicationSeconds = publicationSeconds,
            sourcePublishCount = published.PublishCount,
            sourceDeliveriesPerSecond = deliveries / publicationSeconds,
            completionSeconds = seconds, eventsPerSecond = completion.DeadLetters == 0 ? count / seconds : (double?)null,
            deliveriesPerSecond = (double)completion.Completed / seconds,
            confirmationCompletionSeconds = mode == ConfirmationMode.InboxPersisted && completion.DeadLetters == 0 ? seconds : (double?)null,
            terminalDeliveries = completion.Completed, effects = completion.Effects,
            businessCompletionSeconds = completion.BusinessSeconds,
            businessCompletionRate = deliveries / completion.BusinessSeconds,
            completion.OrdinaryAtOriginalCompletion, completion.OrdinaryAtBusinessCompletion,
            destinationOutbox = completion.Ordinary,
            destinationReceiptOutbox = completion.ReceiptOutbox,
            destinationOutboxDrainSeconds = completion.OrdinarySeconds,
            destinationOutboxDrainRate = deliveries / completion.OrdinarySeconds,
            fullDrainSeconds = completion.FullSeconds,
            fullDrainRate = (deliveries + completion.Ordinary.Published) / completion.FullSeconds,
            ordinaryP95 = ObservedPercentile(ordinaryLatency, 0.95), ordinaryP99 = ObservedPercentile(ordinaryLatency, 0.99),
            ordinaryEndToEndP95 = ObservedPercentile(ordinaryEndToEnd, 0.95),
            ordinaryEndToEndP99 = ObservedPercentile(ordinaryEndToEnd, 0.99),
            observerTransactions = completion.ObserverTransactions,
            sampledInFlightHighWater = completion.SampledHighWater,
            confirmationWindow = ReadBenchmarkSetting("ORDERPRO_CONFIRM_WINDOW", 0),
            confirmationPriorityBurst = ReadBenchmarkSetting("ORDERPRO_CONFIRM_PRIORITY", 0),
            confirmationQueue,
            unrecoveredDeadLetters = completion.DeadLetters,
            averageLatencyMs = duration.Length == 0 ? (double?)null : duration.Average(),
            p50 = ObservedPercentile(duration, 0.50), p95 = ObservedPercentile(duration, 0.95), p99 = ObservedPercentile(duration, 0.99),
            cpuSeconds, allocatedBytes, gcCollections, workingSetMiB = process.WorkingSet64 / 1048576d, retries,
            confirmationSqlDeadlockRetries = samples.ConfirmationDeadlockRetries,
            retryCounters = samples.RetryCounters,
            sqlExecutions = after.Executions - before.Executions, sqlReads = after.LogicalReads - before.LogicalReads,
            sqlPhysicalReads = after.PhysicalReads - before.PhysicalReads,
            sqlElapsedMs = (after.ElapsedMicroseconds - before.ElapsedMicroseconds) / 1000d,
            sqlQueryCpuMs = (after.WorkerMicroseconds - before.WorkerMicroseconds) / 1000d,
            sqlLockWaitMs = after.LockWaitMilliseconds - before.LockWaitMilliseconds,
            // This database-wide cumulative counter includes observer snapshot transactions.
            sqlDatabaseTransactions = after.Transactions - before.Transactions,
            admissionLogicalReads = admissionCacheComplete ? after.AdmissionReads - before.AdmissionReads : (long?)null,
            admissionExecutions = samples.AdmissionSamples,
            admissionSqlElapsedMs = admissionCacheComplete
                ? (after.AdmissionElapsedMicroseconds - before.AdmissionElapsedMicroseconds) / 1000d : (double?)null,
            admissionCacheComplete,
            inboxClaimLogicalReads = after.InboxClaimReads - before.InboxClaimReads,
            inboxClaimExecutions = after.InboxClaimExecutions - before.InboxClaimExecutions,
            outboxClaimLogicalReads = after.OutboxClaimReads - before.OutboxClaimReads,
            outboxClaimExecutions = after.OutboxClaimExecutions - before.OutboxClaimExecutions,
            efTransactionDurationMs = sqlTransactionDuration,
            sqlConnectionStatistics,
            stages = samples.Summarize()
        })], ct);
        Assert.Equal(0, completion.DeadLetters);
        Assert.Equal(deliveries, completion.Completed);
        Assert.Equal(deliveries, completion.Effects);
        Assert.Equal(new OutboxStatusCounts(deliveries, deliveries, 0, 0), completion.Ordinary);
        int expectedReceipts = mode == ConfirmationMode.InboxPersisted ? deliveries : 0;
        Assert.Equal(new OutboxStatusCounts(expectedReceipts, expectedReceipts, 0, 0), completion.ReceiptOutbox);
        Assert.Equal(deliveries, ordinaryTiming.Length);
        if (confirmationAudit is not null)
        {
            Assert.Equal(deliveries, confirmationAudit.Recorded);
            Assert.Equal(deliveries, confirmationAudit.Finalized);
            if (fastConfirmation)
            {
                Assert.Equal(0, confirmationAudit.WorkerClaims);
            }
        }
    }

    private sealed record ConfirmationAudit(int Recorded, int Finalized, int WorkerClaims);

    private static async Task<BenchmarkCompletion> WaitForBenchmarkCompletionAsync(
        string connectionString, DateTime started, int finalState, int count,
        string[] targets, Stopwatch timer, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        int total = count * targets.Length;
        int polls = 0;
        int highWater = 0;
        double? deliverySeconds = null;
        double? businessSeconds = null;
        double? ordinarySeconds = null;
        OutboxStatusCounts? ordinaryAtOriginalCompletion = null;
        OutboxStatusCounts? ordinaryAtBusinessCompletion = null;
        while (true)
        {
            await using DbTransaction transaction = await connection.BeginTransactionAsync(IsolationLevel.Snapshot, ct);
            BenchmarkDeliveryStatus status = await connection.QuerySingleAsync<BenchmarkDeliveryStatus>(new CommandDefinition("""
                /* unified-benchmark-observer */
                SELECT COUNT(CASE WHEN delivery.Status=@finalState THEN 1 END) AS Completed,
                       COUNT(CASE WHEN delivery.Status=6 OR (delivery.Status<>@finalState AND receipt.Id IS NOT NULL)
                         THEN 1 END) AS DeadLetters,
                       COUNT(CASE WHEN delivery.Status IN (1,3,5) AND delivery.ConfirmationMode=1 THEN 1 END) AS InFlight
                FROM UnifiedSource.OutboxMessages delivery
                LEFT JOIN UnifiedSource.InboxMessages receipt ON receipt.EventId=delivery.EventId
                    AND receipt.SourceModule=delivery.TargetModule
                    AND receipt.HandlerKey=N'orderpro.inbox-persisted' AND receipt.Status=4
                WHERE delivery.OccurredOnUtc>=@started AND delivery.EventKind=1 AND delivery.TargetModule IN @targets
                """, new { started, finalState, targets }, transaction, cancellationToken: ct));
            int effects = 0;
            OutboxStatusCounts ordinary = new(0, 0, 0, 0);
            foreach (string target in targets)
            {
                // Effect and untargeted outgoing event share the synthetic event ID.
                string schema = FixtureSchema(target);
                DestinationStatus destination = await connection.QuerySingleAsync<DestinationStatus>(new CommandDefinition($"""
                    /* unified-benchmark-observer */
                    SELECT COUNT(effect.Id) AS Effects,COUNT(outgoing.Id) AS Staged,
                        COUNT(CASE WHEN outgoing.Status=2 AND outgoing.PublishedAtUtc IS NOT NULL THEN 1 END) AS Published,
                        COUNT(CASE WHEN outgoing.Id IS NOT NULL AND outgoing.Status<>6
                            AND (outgoing.Status<>2 OR outgoing.PublishedAtUtc IS NULL) THEN 1 END) AS Pending,
                        COUNT(CASE WHEN outgoing.Status=6 THEN 1 END) AS DeadLetters
                    FROM UnifiedSource.OutboxMessages delivery
                    LEFT JOIN {schema}.UnifiedEffect effect ON effect.Id=delivery.EventId
                    LEFT JOIN {schema}.OutboxMessages outgoing ON outgoing.Id=delivery.EventId
                        AND outgoing.EventId=delivery.EventId AND outgoing.EventKind=1 AND outgoing.TargetModule IS NULL
                        AND outgoing.Type=@contract
                    WHERE delivery.OccurredOnUtc>=@started AND delivery.EventKind=1 AND delivery.TargetModule=@target
                    """, new { started, target, contract = MessageUrn.ForTypeString<UnifiedEffectEvent>() }, transaction, cancellationToken: ct));
                effects += destination.Effects;
                ordinary = new OutboxStatusCounts(ordinary.Staged + destination.Staged, ordinary.Published + destination.Published,
                    ordinary.Pending + destination.Pending, ordinary.DeadLetters + destination.DeadLetters);
            }
            double observed = timer.Elapsed.TotalSeconds;
            Assert.InRange(status.Completed, 0, total);
            Assert.InRange(effects, 0, total);
            if (effects == total && !businessSeconds.HasValue)
            {
                businessSeconds = observed;
                ordinaryAtBusinessCompletion = ordinary;
            }
            if (status.Completed + status.DeadLetters == total && !deliverySeconds.HasValue)
            {
                deliverySeconds = observed;
                ordinaryAtOriginalCompletion = ordinary;
            }
            if (ordinary.Published == total)
            {
                ordinarySeconds ??= observed;
            }
            bool originalAndOrdinaryDrained = deliverySeconds.HasValue && businessSeconds.HasValue && ordinarySeconds.HasValue;
            OutboxStatusCounts receiptOutbox = new(0, 0, 0, 0);
            if (finalState == 4 && (originalAndOrdinaryDrained || status.DeadLetters > 0 || ordinary.DeadLetters > 0))
            {
                receiptOutbox = await ReadDestinationReceiptsAsync(connection, transaction, started, targets, ct);
            }
            await transaction.CommitAsync(ct);
            polls++;
            highWater = Math.Max(highWater, status.InFlight);
            bool receiptsDrained = finalState != 4 || receiptOutbox.Published == total;
            if ((originalAndOrdinaryDrained && receiptsDrained)
                || status.DeadLetters > 0 || ordinary.DeadLetters > 0 || receiptOutbox.DeadLetters > 0)
            {
                return new BenchmarkCompletion(deliverySeconds ?? observed, businessSeconds, status.Completed, effects,
                    status.DeadLetters, polls, highWater, ordinaryAtOriginalCompletion, ordinaryAtBusinessCompletion,
                    ordinary, ordinarySeconds, observed, receiptOutbox);
            }
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }

    private sealed record BenchmarkCompletion(double DeliverySeconds, double? BusinessSeconds, int Completed, int Effects,
        int DeadLetters, int ObserverTransactions, int SampledHighWater, OutboxStatusCounts? OrdinaryAtOriginalCompletion,
        OutboxStatusCounts? OrdinaryAtBusinessCompletion, OutboxStatusCounts Ordinary, double? OrdinarySeconds, double FullSeconds,
        OutboxStatusCounts ReceiptOutbox);

    private sealed record BenchmarkDeliveryStatus(int Completed, int DeadLetters, int InFlight);
    private sealed record DestinationStatus(int Effects, int Staged, int Published, int Pending, int DeadLetters);
    private sealed record OutboxStatusCounts(int Staged, int Published, int Pending, int DeadLetters);
    private sealed record OrdinaryOutboxTiming(double Milliseconds, double EndToEndMilliseconds);

    private static string FixtureSchema(string target) => target == "south" ? "UnifiedSouth" : "UnifiedNorth";

    private static async Task<OutboxStatusCounts> ReadDestinationReceiptsAsync(SqlConnection connection,
        DbTransaction transaction, DateTime started, string[] targets, CancellationToken ct)
    {
        OutboxStatusCounts total = new(0, 0, 0, 0);
        foreach (string target in targets)
        {
            string schema = FixtureSchema(target);
            OutboxStatusCounts receipts = await connection.QuerySingleAsync<OutboxStatusCounts>(new CommandDefinition($"""
                /* unified-benchmark-observer */
                SELECT COUNT(*) AS Staged,COUNT(CASE WHEN receipt.Status=2 AND receipt.PublishedAtUtc IS NOT NULL THEN 1 END) AS Published,
                    COUNT(CASE WHEN receipt.Status<>6 AND (receipt.Status<>2 OR receipt.PublishedAtUtc IS NULL) THEN 1 END) AS Pending,
                    COUNT(CASE WHEN receipt.Status=6 THEN 1 END) AS DeadLetters
                FROM UnifiedSource.OutboxMessages delivery
                JOIN {schema}.OutboxMessages receipt ON receipt.CausationId=delivery.Id AND receipt.EventId=delivery.EventId AND receipt.EventKind=2
                WHERE delivery.OccurredOnUtc>=@started AND delivery.EventKind=1 AND delivery.TargetModule=@target;
                """, new { started, target }, transaction, cancellationToken: ct));
            total = new OutboxStatusCounts(total.Staged + receipts.Staged, total.Published + receipts.Published,
                total.Pending + receipts.Pending, total.DeadLetters + receipts.DeadLetters);
        }
        return total;
    }

    private static async Task<OrdinaryOutboxTiming[]> ReadOrdinaryOutboxTimingAsync(string connectionString,
        DateTime started, string[] targets, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var result = new List<OrdinaryOutboxTiming>();
        foreach (string target in targets)
        {
            string schema = FixtureSchema(target);
            result.AddRange(await connection.QueryAsync<OrdinaryOutboxTiming>(new CommandDefinition($"""
                SELECT CONVERT(float,DATEDIFF_BIG(millisecond,outgoing.OccurredOnUtc,outgoing.PublishedAtUtc)) AS Milliseconds,
                    CONVERT(float,DATEDIFF_BIG(millisecond,delivery.OccurredOnUtc,outgoing.PublishedAtUtc)) AS EndToEndMilliseconds
                FROM UnifiedSource.OutboxMessages delivery
                JOIN {schema}.OutboxMessages outgoing ON outgoing.Id=delivery.EventId AND outgoing.EventId=delivery.EventId
                    AND outgoing.EventKind=1 AND outgoing.Status=2 AND outgoing.PublishedAtUtc IS NOT NULL
                    AND outgoing.TargetModule IS NULL AND outgoing.Type=@contract
                WHERE delivery.OccurredOnUtc>=@started AND delivery.EventKind=1 AND delivery.TargetModule=@target;
                """, new { started, target, contract = MessageUrn.ForTypeString<UnifiedEffectEvent>() }, cancellationToken: ct)));
        }
        return [.. result];
    }

    private static async Task<object[]> ReadConfirmationStagesAsync(
        string connectionString, DateTime started, string[] targets, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using DbTransaction transaction = await connection.BeginTransactionAsync(IsolationLevel.Snapshot, ct);
        var result = new List<object>(targets.Length);
        foreach (string target in targets)
        {
            string schema = FixtureSchema(target);
            ConfirmationStage[] rows = [.. await connection.QueryAsync<ConfirmationStage>(new CommandDefinition($"""
                SELECT DATEDIFF_BIG(millisecond,delivery.PublishedAtUtc,persisted.OccurredOnUtc) AS PublishToPersist,
                       DATEDIFF_BIG(millisecond,persisted.OccurredOnUtc,receipt.OccurredOnUtc) AS PersistToStage,
                       DATEDIFF_BIG(millisecond,receipt.OccurredOnUtc,receipt.PublishedAtUtc) AS StageToPublish,
                       DATEDIFF_BIG(millisecond,receipt.PublishedAtUtc,received.OccurredOnUtc) AS PublishToReceive,
                       DATEDIFF_BIG(millisecond,received.OccurredOnUtc,received.ProcessedOnUtc) AS ReceiveToProcess,
                       DATEDIFF_BIG(millisecond,delivery.PublishedAtUtc,delivery.ConfirmedAtUtc) AS PublishToConfirm,
                       receipt.OccurredOnUtc AS ReceiptStaged,receipt.PublishedAtUtc AS ReceiptPublished
                FROM UnifiedSource.OutboxMessages delivery
                LEFT JOIN {schema}.InboxMessages persisted ON persisted.MessageId=delivery.Id AND persisted.HandlerKey=N'probe.v1'
                LEFT JOIN {schema}.OutboxMessages receipt ON receipt.EventKind=2 AND receipt.CausationId=delivery.Id
                LEFT JOIN UnifiedSource.InboxMessages received ON received.MessageId=receipt.Id AND received.HandlerKey=N'orderpro.inbox-persisted'
                WHERE delivery.OccurredOnUtc>=@started AND delivery.EventKind=1 AND delivery.TargetModule=@target
                """, new { started, target }, transaction, cancellationToken: ct))];
            result.Add(new
            {
                target,
                publishToPersist = Summarize(rows.Select(row => row.PublishToPersist)),
                persistToStage = Summarize(rows.Select(row => row.PersistToStage)),
                stageToPublish = Summarize(rows.Select(row => row.StageToPublish)),
                publishToReceive = Summarize(rows.Select(row => row.PublishToReceive)),
                receiveToProcess = Summarize(rows.Select(row => row.ReceiveToProcess)),
                publishToConfirm = Summarize(rows.Select(row => row.PublishToConfirm)),
                receiptFlow = rows.SelectMany(row => new[] { (At: row.ReceiptStaged, Staged: true), (At: row.ReceiptPublished, Staged: false) })
                    .Where(item => item.At.HasValue).GroupBy(item => (int)(item.At!.Value - started).TotalSeconds / 5)
                    .OrderBy(bucket => bucket.Key).Select(bucket => new
                    {
                        bucket.Key, Seconds = bucket.Key * 5, Staged = bucket.Count(item => item.Staged),
                        Published = bucket.Count(item => !item.Staged)
                    }).ToArray()
            });
        }
        await transaction.CommitAsync(ct);
        return [.. result];

        static object Summarize(IEnumerable<long?> values)
        {
            double[] ordered = [.. values.OfType<long>().Select(value => (double)value).Order()];
            return new
            {
                count = ordered.Length,
                p50 = ObservedPercentile(ordered, 0.50),
                p95 = ObservedPercentile(ordered, 0.95),
                p99 = ObservedPercentile(ordered, 0.99)
            };
        }
    }

    private sealed record ConfirmationStage(long? PublishToPersist, long? PersistToStage, long? StageToPublish,
        long? PublishToReceive, long? ReceiveToProcess, long? PublishToConfirm, DateTime? ReceiptStaged, DateTime? ReceiptPublished);

    private static Task<BenchmarkSqlCounters> ReadBenchmarkSqlAsync(MessagingTestDb<UnifiedSource> db, CancellationToken ct) =>
        db.Database.SqlQueryRaw<BenchmarkSqlCounters>("""
            /* unified-benchmark-observer */
            SELECT COALESCE(SUM(q.execution_count),0) AS Executions, COALESCE(SUM(q.total_logical_reads),0) AS LogicalReads,
                COALESCE(SUM(q.total_worker_time),0) AS WorkerMicroseconds,
                COALESCE(SUM(q.total_physical_reads),0) AS PhysicalReads,
                COALESCE(SUM(q.total_elapsed_time),0) AS ElapsedMicroseconds,
                COALESCE((SELECT SUM(row_lock_wait_in_ms + page_lock_wait_in_ms)
                    FROM sys.dm_db_index_operational_stats(DB_ID(),NULL,NULL,NULL)),0) AS LockWaitMilliseconds,
                (SELECT MAX(cntr_value) FROM sys.dm_os_performance_counters WHERE counter_name=N'Transactions/sec'
                    AND cntr_type=272696576 AND instance_name=DB_NAME() AND RTRIM(object_name) LIKE N'%:Databases') AS Transactions,
                COALESCE(SUM(CASE WHEN kind.Id=1 THEN q.total_logical_reads END),0) AS AdmissionReads,
                COALESCE(SUM(CASE WHEN kind.Id=1 THEN q.execution_count END),0) AS AdmissionExecutions,
                COALESCE(SUM(CASE WHEN kind.Id=1 THEN q.total_elapsed_time END),0) AS AdmissionElapsedMicroseconds,
                COALESCE(SUM(CASE WHEN kind.Id=2 THEN q.total_logical_reads END),0) AS InboxClaimReads,
                COALESCE(SUM(CASE WHEN kind.Id=2 THEN q.execution_count END),0) AS InboxClaimExecutions,
                COALESCE(SUM(CASE WHEN kind.Id=3 THEN q.total_logical_reads END),0) AS OutboxClaimReads,
                COALESCE(SUM(CASE WHEN kind.Id=3 THEN q.execution_count END),0) AS OutboxClaimExecutions
            FROM sys.dm_exec_query_stats q
            CROSS APPLY sys.dm_exec_plan_attributes(q.plan_handle) p
            CROSS APPLY sys.dm_exec_sql_text(q.sql_handle) AS sqlText
            CROSS APPLY (VALUES (SUBSTRING(sqlText.text,1+q.statement_start_offset/2,
                (CASE WHEN q.statement_end_offset=-1 THEN DATALENGTH(sqlText.text) ELSE q.statement_end_offset END
                -q.statement_start_offset)/2+1))) AS statementSql(Text)
            CROSS APPLY (VALUES (CASE WHEN statementSql.Text LIKE N'%SELECT @occupied=COUNT(*)%' THEN 1
                WHEN statementSql.Text LIKE N'%UPDATE delivery SET Status=1%' THEN
                    CASE WHEN statementSql.Text LIKE N'%InboxMessages]%' THEN 2 ELSE 3 END
                ELSE 0 END)) AS kind(Id)
            WHERE p.attribute=N'dbid' AND TRY_CONVERT(int,p.value)=DB_ID()
                AND sqlText.text NOT LIKE N'%unified-benchmark-observer%'
            """).SingleAsync(ct);

    private static double? ObservedPercentile(double[] ordered, double fraction) =>
        ordered.Length == 0 ? null : Percentile(ordered, fraction);

    private static double Percentile(double[] ordered, double fraction) =>
        ordered[(int)Math.Ceiling(ordered.Length * fraction) - 1];

    private sealed record BenchmarkSqlCounters(long Executions, long LogicalReads, long WorkerMicroseconds,
        long PhysicalReads, long ElapsedMicroseconds, long LockWaitMilliseconds, long? Transactions,
        long AdmissionReads, long AdmissionExecutions, long AdmissionElapsedMicroseconds,
        long InboxClaimReads, long InboxClaimExecutions, long OutboxClaimReads, long OutboxClaimExecutions);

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
        private readonly string database;
        private int disposed;

        public DatabaseSamples(string database)
        {
            this.database = database;
            subscription = DiagnosticListener.AllListeners.Subscribe(this);
        }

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
            if (item.Value is ConnectionEventData { Connection: SqlConnection connection } && connection.Database == database)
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
                if (transaction.Transaction.Connection?.Database == database)
                {
                    starts.TryAdd(transaction.TransactionId, Stopwatch.GetTimestamp());
                }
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
            if (Interlocked.Exchange(ref disposed, 1) != 0)
            {
                return;
            }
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
        private int publishCount;

        internal TaskCompletionSource<double> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int PublishCount => Volatile.Read(ref publishCount);
        internal void Track(Guid eventId) => events.TryAdd(eventId, 0);

        public Task PreSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;

        public Task PostSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope { SourceModule: "source" } envelope
                && events.ContainsKey(envelope.EventId))
            {
                Interlocked.Increment(ref publishCount);
                if (messages.TryAdd(envelope.MessageId, 0) && Interlocked.Increment(ref publishedCount) == expected)
                {
                    Completed.TrySetResult(timer.Elapsed.TotalSeconds);
                }
            }

            return Task.CompletedTask;
        }

        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private sealed class StageSamples : IDisposable
    {
        private readonly MeterListener listener = new();
        private readonly ConcurrentDictionary<string, ConcurrentQueue<double>> measurements = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, long> retryCounters = new(StringComparer.Ordinal);
        private long confirmationDeadlockRetries;
        private long admissionSamples;
        private int disposed;

        internal long ConfirmationDeadlockRetries => Interlocked.Read(ref confirmationDeadlockRetries);
        internal long AdmissionSamples => Interlocked.Read(ref admissionSamples);
        internal IReadOnlyDictionary<string, long> RetryCounters => retryCounters;

        internal StageSamples()
        {
            listener.InstrumentPublished = static (instrument, target) =>
            {
                if (instrument.Meter.Name == "OrderPro.ModuleMessaging" &&
                    instrument.Name is "orderpro.messaging.stage.duration" or "orderpro.messaging.worker.idle_delay"
                        or "orderpro.messaging.retries" or "orderpro.messaging.confirmation.retries"
                        or "orderpro.messaging.transport.retries" or "orderpro.messaging.lease_reclaims"
                        or "orderpro.messaging.confirmation.admission_sample")
                {
                    target.EnableMeasurementEvents(instrument);
                }
            };
            listener.SetMeasurementEventCallback<double>((_, value, tags, _) => Record(value, tags));
            listener.SetMeasurementEventCallback<int>((instrument, value, tags, _) =>
            {
                if (instrument.Name == "orderpro.messaging.confirmation.admission_sample")
                {
                    Interlocked.Increment(ref admissionSamples);
                }
                else
                {
                    Record(value, tags);
                }
            });
            listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                string? module = null;
                string? reason = null;
                foreach (KeyValuePair<string, object?> tag in tags)
                {
                    if (tag.Key == "module")
                    {
                        module = tag.Value as string;
                    }
                    else if (tag.Key is "kind" or "side")
                    {
                        reason = tag.Value as string;
                    }
                    if (tag is { Key: "kind", Value: "confirmation_sql_deadlock" })
                    {
                        Interlocked.Add(ref confirmationDeadlockRetries, value);
                    }
                }
                retryCounters.AddOrUpdate($"{module}.{instrument.Name}.{reason}", value, (_, count) => count + value);
            });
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

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0)
            {
                listener.Dispose();
            }
        }
    }
}
