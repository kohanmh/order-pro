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
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unified_receipt_batch_preserves_ordinary_turn_and_fences_mixed_outcomes(bool faults)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            string connection = GetOutageConnection(owner);
            var options = new ModuleMessagingOptions
            {
                ConfirmationOutboxPriorityBurst = 3,
                ConfirmationReceiptBatchSize = 3,
                Delivery = new ModuleOutboxOptions { BatchSize = 4, LeaseSeconds = 25, PublishTimeoutSeconds = 5, PollMilliseconds = 75 }
            };
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source",
                options: new ModuleMessagingOptions { ProcessConfirmationsOnReceive = true, ConfirmationTimeoutSeconds = 180 });
            await using ServiceProvider northProvider = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", options: options);
            await using AsyncServiceScope sourceScope = sourceProvider.CreateAsyncScope();
            await using AsyncServiceScope northScope = northProvider.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, ct);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(northScope.ServiceProvider, ct);
            MessagingTestDb<UnifiedSource> source = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            MessagingTestDb<UnifiedNorth> north = northScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
            IBusControl sourceBus = sourceProvider.GetRequiredService<IBusControl>();
            IBusControl northBus = northProvider.GetRequiredService<IBusControl>();
            IHostedService sourceWorker = GetOutageWorker(sourceProvider);
            IHostedService northWorker = GetOutageWorker(northProvider);
            var ordinaryId = Guid.NewGuid();
            await northScope.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<UnifiedNorth>>()
                .PublishAsync(new UnifiedEffectEvent(ordinaryId, DateTime.UtcNow), ct);
            await northScope.ServiceProvider.GetRequiredService<IUnifiedUnitOfWork<UnifiedNorth>>().SaveChangesAsync(ct);
            var ordered = new ReceiptDispatchObserver(ordinaryId);
            using ConnectHandle sending = northBus.ConnectSendObserver(ordered);
            using ConnectHandle publishing = northBus.ConnectPublishObserver(ordered);
            try
            {
                await sourceBus.StartAsync(ct);
                await northBus.StartAsync(ct);
                await sourceWorker.StartAsync(ct);
                for (int index = 0; index < 7; index++)
                {
                    await StageUnifiedProbeAsync(sourceProvider, new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false),
                        ConfirmationMode.InboxPersisted, ["north"], true, ct);
                }

                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventKind=2 AND Status=0
                    """).SingleAsync(ct) == 7, ct);
                Guid[] receipts = [.. await north.Database.SqlQueryRaw<Guid>("""
                    SELECT Id AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventKind=2 ORDER BY OccurredOnUtc,Id
                    """).ToListAsync(ct)];
                if (faults)
                {
                    await north.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedNorth.OutboxMessages SET Destination=N'invalid' WHERE Id={receipts[2]}
                        """, ct);
                }

                await northWorker.StartAsync(ct);
                Guid first = await ordered.First.Task.WaitAsync(ct);
                Assert.Equal(receipts[0], first);
                Assert.Equal(3, await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventKind=2 AND Status=1
                        AND LeaseId=(SELECT LeaseId FROM UnifiedNorth.OutboxMessages WHERE Id={first})
                    """).SingleAsync(ct));
                if (faults)
                {
                    await north.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedNorth.OutboxMessages SET LeaseUntilUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE Id={receipts[1]}
                        """, ct);
                }
                ordered.Release.TrySetResult();

                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventKind=2 AND Status IN (2,6)
                    """).SingleAsync(ct) == 7, ct);
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventKind=1 AND Status=4
                    """).SingleAsync(ct) == (faults ? 6 : 7), ct);
                await WaitUntilUnifiedAsync(async () => await north.Set<UnifiedEffect>().CountAsync(ct) == 7, ct);
                await ordered.Ordinary.Task.WaitAsync(ct);

                if (faults)
                {
                    Assert.Equal(1, ordered.Order.Count(id => id == receipts[1]));
                    Assert.DoesNotContain(receipts[2], ordered.Order);
                    Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE Id={receipts[2]} AND Status=6
                            AND Error=N'JsonException' AND PublishedAtUtc IS NULL AND LeaseId IS NULL
                        """).SingleAsync(ct));
                }
                else
                {
                    Assert.Equal(receipts.Take(3).Append(ordinaryId), ordered.Order.Take(4));
                }
            }
            finally
            {
                ordered.Release.TrySetResult();
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private sealed class ReceiptDispatchObserver(Guid ordinaryId) : ISendObserver, IPublishObserver
    {
        internal ConcurrentQueue<Guid> Order { get; } = new();
        internal TaskCompletionSource<Guid> First { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Ordinary { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PreSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;

        public async Task PostSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope { Contract: "orderpro:inbox-persisted:v1" } receipt)
            {
                Order.Enqueue(receipt.MessageId);
                if (First.TrySetResult(receipt.MessageId))
                {
                    await Release.Task.WaitAsync(context.CancellationToken);
                }
            }
        }

        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
        public Task PrePublish<T>(PublishContext<T> context) where T : class => Task.CompletedTask;
        public Task PostPublish<T>(PublishContext<T> context) where T : class
        {
            if (context.Message is UnifiedEffectEvent outgoing && outgoing.Id == ordinaryId)
            {
                Order.Enqueue(ordinaryId);
                Ordinary.TrySetResult();
            }
            return Task.CompletedTask;
        }

        public Task PublishFault<T>(PublishContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }
}
