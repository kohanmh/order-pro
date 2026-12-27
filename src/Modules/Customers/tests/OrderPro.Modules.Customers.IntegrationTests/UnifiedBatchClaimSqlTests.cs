using System.Collections.Concurrent;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_batch_claimers_fence_waiting_rows_and_flush_mixed_outcomes()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(55));
            CancellationToken token = timeout.Token;
            string connection = GetOutageConnection(owner);
            var options = new ModuleMessagingOptions
            {
                ClaimBatchSize = 4,
                Delivery = new ModuleOutboxOptions { BatchSize = 4, PollMilliseconds = 75,
                    LeaseSeconds = 45, PublishTimeoutSeconds = 8, MaxAttempts = 2 }
            };
            await using ServiceProvider first = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: options);
            await using ServiceProvider second = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: options);
            await using ServiceProvider destination = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north");
            await using AsyncServiceScope sourceScope = first.CreateAsyncScope();
            await using AsyncServiceScope northScope = destination.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, token);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(northScope.ServiceProvider, token);
            MessagingTestDb<UnifiedSource> source = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            MessagingTestDb<UnifiedNorth> north = northScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
            IBusControl[] buses = [first.GetRequiredService<IBusControl>(), second.GetRequiredService<IBusControl>(),
                destination.GetRequiredService<IBusControl>()];
            IHostedService[] workers = [GetOutageWorker(first), GetOutageWorker(second), GetOutageWorker(destination)];
            var published = new ConcurrentDictionary<Guid, int>();
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstPause = new PauseBatchFirstSend(published, release.Task);
            var secondPause = new PauseBatchFirstSend(published, release.Task);
            ConnectHandle firstObserver = buses[0].ConnectSendObserver(firstPause);
            ConnectHandle secondObserver = buses[1].ConnectSendObserver(secondPause);
            DateTime now = DateTime.UtcNow;
            Guid badId = Guid.Empty;
            for (int index = 0; index < 8; index++)
            {
                var probe = new UnifiedProbe(Guid.NewGuid(), now.AddMilliseconds(index), false);
                await StageUnifiedProbeAsync(first, probe, ConfirmationMode.None, ["north"], true, token);
                if (index == 7)
                {
                    badId = await ReadProbeMessageIdAsync(source, probe.Id, token);
                }
            }

            try
            {
                await source.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedSource.OutboxMessages SET Destination=N'invalid' WHERE Id={badId};
                    """, token);
                foreach (IBusControl bus in buses)
                {
                    await bus.StartAsync(token);
                }
                await Task.WhenAll(workers[0].StartAsync(token), workers[1].StartAsync(token));
                Guid[] started = await Task.WhenAll(firstPause.First.Task, secondPause.First.Task).WaitAsync(token);
                int[] owned = [.. await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Status=1 GROUP BY LeaseId
                    """).ToListAsync(token)];
                Assert.Equal(2, owned.Length);
                Assert.All(owned, count => Assert.Equal(4, count));
                Guid expired = await source.Database.SqlQuery<Guid>($"""
                    SELECT TOP(1) Id AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE Status=1 AND Id NOT IN ({started[0]},{started[1]},{badId}) ORDER BY OccurredOnUtc, Id
                    """).SingleAsync(token);
                await source.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedSource.OutboxMessages SET LeaseUntilUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE Id={expired};
                    """, token);

                release.TrySetResult();
                await workers[2].StartAsync(token);
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Status IN (2,6)
                    """).SingleAsync(token) == 8, token);
                await WaitUntilUnifiedAsync(async () => await north.Set<UnifiedEffect>().CountAsync(token) == 7, token);
                Assert.Equal(1, published[expired]);
                Assert.False(published.ContainsKey(badId));
                Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Status=6 AND Id={badId}
                        AND PublishedAtUtc IS NULL AND Error=N'JsonException'
                    """).SingleAsync(token));
                Assert.Equal(7, await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Status=2 AND PublishedAtUtc IS NOT NULL
                    """).SingleAsync(token));
            }
            finally
            {
                release.TrySetResult();
                firstObserver.Disconnect();
                secondObserver.Disconnect();
                foreach (IHostedService worker in workers)
                {
                    await worker.StopAsync(CancellationToken.None);
                }
                foreach (IBusControl bus in buses)
                {
                    await bus.StopAsync(CancellationToken.None);
                }
            }
        }, poolConnections: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unified_batch_maintenance_retires_only_old_or_exhausted_deliveries(bool dedicatedReceipts)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            var options = new ModuleMessagingOptions
            {
                ClaimBatchSize = dedicatedReceipts ? 1 : 4,
                ConfirmationReceiptBatchSize = dedicatedReceipts ? 3 : 1,
                ConfirmationOutboxPriorityBurst = dedicatedReceipts ? 3 : 0,
                Delivery = new ModuleOutboxOptions { MaxAttempts = 2 }
            };
            await using ServiceProvider provider = CreateOutageProvider<UnifiedSource>(
                GetOutageConnection(owner), rabbit, "source", options: options);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(scope.ServiceProvider, ct);
            MessagingTestDb<UnifiedSource> db = scope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            Guid[] events = [.. Enumerable.Range(0, 4).Select(_ => Guid.NewGuid())];
            foreach (Guid eventId in events)
            {
                await StageUnifiedProbeAsync(provider, new UnifiedProbe(eventId, DateTime.UtcNow, false),
                    ConfirmationMode.None, ["north"], true, ct);
            }

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE UnifiedSource.OutboxMessages SET Status=1, AttemptCount=2, LeaseId=NEWID(),
                    LeaseUntilUtc=DATEADD(minute,CASE WHEN EventId={events[0]} THEN -1 ELSE 1 END,SYSUTCDATETIME())
                    WHERE EventId IN ({events[0]},{events[1]});
                UPDATE UnifiedSource.OutboxMessages SET Status=2,
                    ProcessedOnUtc=DATEADD(day,CASE WHEN EventId={events[2]} THEN -30 ELSE 0 END,SYSUTCDATETIME())
                    WHERE EventId IN ({events[2]},{events[3]});
                """, ct);

            IHostedService worker = GetOutageWorker(provider);
            await worker.StartAsync(ct);
            try
            {
                await WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId={events[2]}
                    """).SingleAsync(ct) == 0, ct);
                Assert.Equal(3, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE (EventId={events[0]} AND Status=6 AND Error=N'DeliveryExhausted' AND LeaseId IS NULL)
                        OR (EventId={events[1]} AND Status=1 AND LeaseId IS NOT NULL)
                        OR (EventId={events[3]} AND Status=2)
                    """).SingleAsync(ct));
            }
            finally
            {
                await worker.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    private sealed class PauseBatchFirstSend(ConcurrentDictionary<Guid, int> published, Task release) : ISendObserver
    {
        internal TaskCompletionSource<Guid> First { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PreSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;

        public Task PostSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope { SourceModule: "source" } envelope)
            {
                published.AddOrUpdate(envelope.MessageId, 1, static (_, count) => count + 1);
                if (First.TrySetResult(envelope.MessageId))
                {
                    return release.WaitAsync(context.CancellationToken);
                }
            }

            return Task.CompletedTask;
        }

        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }
}
