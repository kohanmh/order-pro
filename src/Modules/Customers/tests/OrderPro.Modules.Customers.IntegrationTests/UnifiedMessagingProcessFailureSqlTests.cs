using System.Data.Common;
using System.Diagnostics;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private const string ChildPhaseKey = "ORDERPRO_16560_CHILD_PHASE";
    private const string ChildConnectionKey = "ORDERPRO_16560_CHILD_CONNECTION";
    private const string ChildMarkerKey = "ORDERPRO_16560_CHILD_MARKER";
    private const string ChildEventKey = "ORDERPRO_16560_CHILD_EVENT";

    [Theory]
    [InlineData("dispatcher-after-publish")]
    [InlineData("dispatcher-batch-after-publish")]
    [InlineData("receipt-batch-after-publish")]
    [InlineData("receiver-after-inbox-commit")]
    [InlineData("worker-before-business-commit")]
    [InlineData("worker-after-business-commit")]
    [InlineData("confirmation-fast-before-commit")]
    [InlineData("confirmation-fast-after-commit")]
    public async Task Unified_survives_independent_process_termination(string phase)
    {
        Uri rabbit = GetOutageRabbit();
        string? childPhase = Environment.GetEnvironmentVariable(ChildPhaseKey);
        if (childPhase is not null)
        {
            if (phase == childPhase)
            {
                await RunCrashChildAsync(phase, rabbit, TestContext.Current.CancellationToken);
            }

            return;
        }

        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(60));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            bool fastCrash = phase.StartsWith("confirmation-fast-", StringComparison.Ordinal);
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", receive: !fastCrash);
            await using ServiceProvider northProvider = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north");
            await using AsyncServiceScope sourceScope = sourceProvider.CreateAsyncScope();
            await using AsyncServiceScope northScope = northProvider.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, token);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(northScope.ServiceProvider, token);
            MessagingTestDb<UnifiedSource> source = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            MessagingTestDb<UnifiedNorth> north = northScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();

            IBusControl sourceBus = sourceProvider.GetRequiredService<IBusControl>();
            IBusControl northBus = northProvider.GetRequiredService<IBusControl>();
            IHostedService sourceWorker = GetOutageWorker(sourceProvider);
            IHostedService northWorker = GetOutageWorker(northProvider);
            var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
            Guid originalMessage = await ReadProbeMessageIdAsync(source, probe.Id, token);
            bool batchDispatcher = phase == "dispatcher-batch-after-publish";
            bool receiptBatch = phase == "receipt-batch-after-publish";
            bool dispatcher = batchDispatcher || phase == "dispatcher-after-publish";
            var companions = new Dictionary<Guid, Guid>();
            if (batchDispatcher || receiptBatch)
            {
                for (int index = 0; index < 2; index++)
                {
                    var companion = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow.AddMilliseconds(index + 1), false);
                    await StageUnifiedProbeAsync(sourceProvider, companion, ConfirmationMode.InboxPersisted, ["north"], true, token);
                    companions.Add(companion.Id, await ReadProbeMessageIdAsync(source, companion.Id, token));
                }
            }
            try
            {
                if (fastCrash)
                {
                    await sourceBus.StartAsync(token);
                    await northBus.StartAsync(token);
                    await sourceWorker.StartAsync(token);
                    await northWorker.StartAsync(token);
                    await VerifyConfirmationCrashAsync(phase, connection, rabbit, source, north, probe.Id, originalMessage, token);
                    return;
                }

                if (!dispatcher)
                {
                    await sourceBus.StartAsync(token);
                    await sourceWorker.StartAsync(token);
                }

                if (receiptBatch)
                {
                    await northBus.StartAsync(token);
                    await WaitUntilUnifiedAsync(async () => await north.Database.SqlQueryRaw<int>("""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE Status=0 AND EventKind=2
                        """).SingleAsync(token) == 3, token);
                    await KillCrashChildAsync(phase, connection, probe.Id, token);
                    Assert.Equal(3, await north.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages
                        WHERE EventKind=2 AND Status=1 AND PublishedAtUtc IS NULL AND
                            LeaseId=(SELECT LeaseId FROM UnifiedNorth.OutboxMessages WHERE EventId={probe.Id} AND EventKind=2)
                        """).SingleAsync(token));
                    await northWorker.StartAsync(token);
                    await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                    foreach ((Guid eventId, Guid messageId) in companions)
                    {
                        await WaitForRecoveredProbeAsync(source, north, eventId, messageId, token);
                    }
                    return;
                }

                if (phase.StartsWith("worker-", StringComparison.Ordinal))
                {
                    await northBus.StartAsync(token);
                    await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE MessageId={originalMessage} AND Status=0
                        """).SingleAsync(token) == 1, token);
                }

                await KillCrashChildAsync(phase, connection, probe.Id, token);
                if (dispatcher)
                {
                    Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                        WHERE Id={originalMessage} AND Status=1 AND PublishedAtUtc IS NULL
                        """).SingleAsync(token));
                    if (batchDispatcher)
                    {
                        Assert.Equal(3, await source.Database.SqlQuery<int>($"""
                            SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                            WHERE Status=1 AND PublishedAtUtc IS NULL AND
                                LeaseId=(SELECT LeaseId FROM UnifiedSource.OutboxMessages WHERE Id={originalMessage})
                            """).SingleAsync(token));
                    }
                    await sourceBus.StartAsync(token);
                    await sourceWorker.StartAsync(token);
                }

                if (phase == "receiver-after-inbox-commit")
                {
                    Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE MessageId={originalMessage} AND Status=0
                        """).SingleAsync(token));
                }

                int effectsAfterKill = await north.Set<UnifiedEffect>().CountAsync(row => row.Id == probe.Id, token);
                Assert.Equal(phase == "worker-after-business-commit" ? 1 : 0, effectsAfterKill);
                if (!phase.StartsWith("worker-", StringComparison.Ordinal))
                {
                    await northBus.StartAsync(token);
                }

                await northWorker.StartAsync(token);
                await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                foreach ((Guid eventId, Guid messageId) in companions)
                {
                    await WaitForRecoveredProbeAsync(source, north, eventId, messageId, token);
                }
            }
            finally
            {
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private static async Task VerifyConfirmationCrashAsync(string phase, string connection, Uri rabbit,
        MessagingTestDb<UnifiedSource> source, MessagingTestDb<UnifiedNorth> north, Guid eventId, Guid original, CancellationToken ct)
    {
        await KillCrashChildAsync(phase, connection, eventId, ct);
        bool afterCommit = phase == "confirmation-fast-after-commit";
        int recorded = await source.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages
            WHERE CausationId={original} AND HandlerKey=N'orderpro.inbox-persisted'
            """).SingleAsync(ct);
        Assert.Equal(afterCommit ? 1 : 0, recorded);
        DateTime? beforeRecovery = await source.Database.SqlQuery<DateTime?>($"""
            SELECT ConfirmedAtUtc AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={original}
            """).SingleAsync(ct);
        Assert.Equal(afterCommit, beforeRecovery.HasValue);

        await using ServiceProvider recovery = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source",
            options: new ModuleMessagingOptions { ProcessConfirmationsOnReceive = true });
        IBusControl bus = recovery.GetRequiredService<IBusControl>();
        var redelivery = new ObserveConfirmationRedelivery(eventId);
        using ConnectHandle observer = bus.ConnectConsumeObserver(redelivery);
        await bus.StartAsync(ct);
        try
        {
            await redelivery.Completed.Task.WaitAsync(ct);
            await WaitForRecoveredProbeAsync(source, north, eventId, original, ct);
            Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages
                WHERE CausationId={original} AND HandlerKey=N'orderpro.inbox-persisted'
                    AND Status=3 AND ProcessedOnUtc IS NOT NULL AND AttemptCount=0
                """).SingleAsync(ct));
            if (afterCommit)
            {
                Assert.Equal(beforeRecovery, await source.Database.SqlQuery<DateTime?>($"""
                    SELECT ConfirmedAtUtc AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={original}
                    """).SingleAsync(ct));
            }
        }
        finally
        {
            await bus.StopAsync(CancellationToken.None);
        }
    }

    private static async Task KillCrashChildAsync(string phase, string connection, Guid eventId, CancellationToken ct)
    {
        string marker = Path.Combine(Path.GetTempPath(), $"orderpro-16560-crash-{Guid.NewGuid():N}.ready");
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(typeof(CustomersCommandPersistenceSqlTests).Assembly.Location);
        start.ArgumentList.Add("-method");
        start.ArgumentList.Add("*Unified_survives_independent_process_termination*");
        start.Environment[ChildPhaseKey] = phase;
        start.Environment[ChildMarkerKey] = marker;
        start.Environment[ChildConnectionKey] = connection;
        start.Environment[ChildEventKey] = eventId.ToString("D");
        using Process child = Process.Start(start) ?? throw new InvalidOperationException("The fault-injection process could not start.");
        Task<string> output = child.StandardOutput.ReadToEndAsync(ct);
        Task<string> errors = child.StandardError.ReadToEndAsync(ct);
        try
        {
            await WaitUntilUnifiedAsync(() => Task.FromResult(File.Exists(marker) || child.HasExited), ct);
            if (child.HasExited)
            {
                Assert.Fail($"The fault-injection process exited before reaching {phase}. Exit code {child.ExitCode}. {await output} {await errors}");
            }

            Assert.NotEqual(Environment.ProcessId, child.Id);
            child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync(ct);
            Assert.NotEqual(0, child.ExitCode);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: true);
                await child.WaitForExitAsync(CancellationToken.None);
            }

            File.Delete(marker);
        }
    }

    private static async Task RunCrashChildAsync(string phase, Uri rabbit, CancellationToken ct)
    {
        string connection = Environment.GetEnvironmentVariable(ChildConnectionKey)!;
        string marker = Environment.GetEnvironmentVariable(ChildMarkerKey)!;
        var id = Guid.Parse(Environment.GetEnvironmentVariable(ChildEventKey)!);
        AssertOutageDatabase(new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection));
        if (phase == "receipt-batch-after-publish")
        {
            var options = new ModuleMessagingOptions
            {
                ConfirmationOutboxPriorityBurst = 3, ConfirmationReceiptBatchSize = 3,
                Delivery = new ModuleOutboxOptions { BatchSize = 4, PollMilliseconds = 75, LeaseSeconds = 12, PublishTimeoutSeconds = 2 }
            };
            await using ServiceProvider destination = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north",
                options: options, receive: false);
            IBusControl destinationBus = destination.GetRequiredService<IBusControl>();
            var pause = new PauseUnifiedPublish(id, ct, "north");
            using ConnectHandle observer = destinationBus.ConnectSendObserver(pause);
            await destinationBus.StartAsync(ct);
            await GetOutageWorker(destination).StartAsync(ct);
            await pause.BrokerAccepted.Task.WaitAsync(ct);
            await PauseUntilKilledAsync(marker, ct);
            return;
        }
        if (phase.StartsWith("confirmation-fast-", StringComparison.Ordinal))
        {
            IInterceptor pause = phase == "confirmation-fast-before-commit"
                ? new PauseBeforeSqlCommit(marker)
                : new PauseAfterSqlCommit(marker);
            await using ServiceProvider receiptSource = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", pause,
                options: new ModuleMessagingOptions { ProcessConfirmationsOnReceive = true });
            await receiptSource.GetRequiredService<IBusControl>().StartAsync(ct);
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return;
        }

        if (phase is "dispatcher-after-publish" or "dispatcher-batch-after-publish")
        {
            ModuleMessagingOptions? options = phase == "dispatcher-batch-after-publish"
                ? new ModuleMessagingOptions
                {
                    ClaimBatchSize = 4,
                    Delivery = new ModuleOutboxOptions
                    {
                        BatchSize = 4, PollMilliseconds = 75, LeaseSeconds = 8, PublishTimeoutSeconds = 2,
                        MaxAttempts = 2, InitialRetryMilliseconds = 75, MaxRetryMilliseconds = 200
                    }
                }
                : null;
            await using ServiceProvider source = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: options);
            IBusControl sourceBus = source.GetRequiredService<IBusControl>();
            var pause = new PauseUnifiedPublish(id, ct);
            sourceBus.ConnectSendObserver(pause);
            await sourceBus.StartAsync(ct);
            await GetOutageWorker(source).StartAsync(ct);
            await pause.BrokerAccepted.Task.WaitAsync(ct);
            await PauseUntilKilledAsync(marker, ct);
            return;
        }

        IInterceptor interceptor = phase == "worker-before-business-commit"
            ? new PauseAfterBusinessSave(id, marker)
            : new PauseAfterSqlCommit(marker);
        await using ServiceProvider north = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", interceptor);
        if (phase == "receiver-after-inbox-commit")
        {
            await north.GetRequiredService<IBusControl>().StartAsync(ct);
        }
        else
        {
            // The parent owns the receiving endpoint. This child runs only the SQL workers.
            await GetOutageWorker(north).StartAsync(ct);
        }

        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
    }

    private static async Task PauseUntilKilledAsync(string marker, CancellationToken ct)
    {
        await File.WriteAllTextAsync(marker, "checkpoint", ct);
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
    }

    private sealed class PauseAfterSqlCommit(string marker) : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default) => PauseUntilKilledAsync(marker, cancellationToken);
    }

    private sealed class PauseBeforeSqlCommit(string marker) : DbTransactionInterceptor
    {
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            await PauseUntilKilledAsync(marker, cancellationToken);
            return result;
        }
    }

    private sealed class ObserveConfirmationRedelivery(Guid eventId) : IConsumeObserver
    {
        internal TaskCompletionSource Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task PostConsume<T>(ConsumeContext<T> context) where T : class
        {
            if (context.ReceiveContext.Redelivered && context.Message is ModuleMessageEnvelope
                { Contract: "orderpro:inbox-persisted:v1" } receipt && receipt.EventId == eventId)
            {
                Completed.TrySetResult();
            }

            return Task.CompletedTask;
        }

        public Task ConsumeFault<T>(ConsumeContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private sealed class PauseAfterBusinessSave(Guid eventId, string marker) : SaveChangesInterceptor
    {
        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<UnifiedEffect>().Any(entry => entry.Entity.Id == eventId) == true)
            {
                await PauseUntilKilledAsync(marker, cancellationToken);
            }

            return result;
        }
    }
}
