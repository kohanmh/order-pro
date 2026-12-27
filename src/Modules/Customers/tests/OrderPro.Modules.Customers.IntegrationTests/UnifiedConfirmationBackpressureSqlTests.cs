using System.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
    public async Task Unified_confirmation_window_bounds_independent_workers_and_drains_without_blocking_recovery(bool versioned)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(60));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            const int limit = 8;
            var sourceOptions = new ModuleMessagingOptions
            {
                ConfirmationInFlightLimit = limit,
                ConfirmationInboxPriorityBurst = 3,
                ClaimBatchSize = 4,
                ConfirmationTimeoutSeconds = 180,
                Delivery = new ModuleOutboxOptions { BatchSize = 4, PollMilliseconds = 75 }
            };
            await using ServiceProvider first = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: sourceOptions);
            await using ServiceProvider second = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: sourceOptions);
            await using ServiceProvider destination = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north",
                options: new ModuleMessagingOptions { ConfirmationOutboxPriorityBurst = 3, ClaimBatchSize = 4 });
            await using AsyncServiceScope sourceScope = first.CreateAsyncScope();
            await using AsyncServiceScope destinationScope = destination.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, token);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(destinationScope.ServiceProvider, token);
            MessagingTestDb<UnifiedSource> source = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            MessagingTestDb<UnifiedNorth> north = destinationScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
            if (versioned)
            {
                await source.Database.ExecuteSqlRawAsync("ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON;", token);
            }
            IBusControl[] buses = [first.GetRequiredService<IBusControl>(), second.GetRequiredService<IBusControl>(),
                destination.GetRequiredService<IBusControl>()];
            IHostedService[] workers = [GetOutageWorker(first), GetOutageWorker(second), GetOutageWorker(destination)];
            const int fresh = 32;
            for (int index = 0; index < fresh; index++)
            {
                await StageUnifiedProbeAsync(first, NewProbe(), ConfirmationMode.InboxPersisted, ["north"], true, token);
            }

            try
            {
                foreach (IBusControl bus in buses)
                {
                    await bus.StartAsync(token);
                }
                await Task.WhenAll(workers[0].StartAsync(token), workers[1].StartAsync(token));
                await WaitUntilUnifiedAsync(async () => await AwaitingAsync() >= limit, token);
                await Task.Delay(TimeSpan.FromSeconds(1), token);
                int saturated = await AwaitingAsync();
                TestContext.Current.TestOutputHelper!.WriteLine($"Snapshot: {versioned}; in-flight at saturation: {saturated}; limit: {limit}; independent workers: 2.");
                // Two independent lanes can each retain at most the initial eight credits.
                Assert.InRange(saturated, limit, 2 * limit);
                Assert.Equal(0, await north.Set<UnifiedEffect>().CountAsync(token));

                UnifiedProbe nonConfirmed = NewProbe();
                UnifiedProbe scheduled = NewProbe();
                UnifiedProbe recovery = NewProbe();
                await StageUnifiedProbeAsync(first, nonConfirmed, ConfirmationMode.None, ["north"], true, token);
                await using (AsyncServiceScope scheduleScope = first.CreateAsyncScope())
                {
                    IServiceProvider scoped = scheduleScope.ServiceProvider;
                    MessagingTestDb<UnifiedSource> scheduledDb = scoped.GetRequiredService<MessagingTestDb<UnifiedSource>>();
                    await using IDbContextTransaction transaction = await scheduledDb.Database.BeginTransactionAsync(token);
                    await scoped.GetRequiredService<ITransactionalEventPublisher<UnifiedSource>>().PublishAsync(
                        scheduled, new EventDeliveryOptions { TargetModules = ["north"] }, token);
                    await scoped.GetRequiredService<IUnifiedUnitOfWork<UnifiedSource>>().SaveChangesAsync(token);
                    await scheduledDb.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.OutboxMessages SET NextAttemptAtUtc=DATEADD(second,-10,SYSUTCDATETIME())
                        WHERE EventId={scheduled.Id};
                        """, token);
                    await transaction.CommitAsync(token);
                }
                await StageUnifiedProbeAsync(first, recovery, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid recoveredMessage = await ReadProbeMessageIdAsync(source, recovery.Id, token);
                await source.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedSource.OutboxMessages SET Status=1, AttemptCount=1, LeaseId=NEWID(),
                        LeaseUntilUtc=DATEADD(second,-10,SYSUTCDATETIME()) WHERE Id={recoveredMessage};
                    """, token);
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE (EventId IN ({nonConfirmed.Id},{scheduled.Id}) AND Status=2) OR (Id={recoveredMessage} AND Status=3)
                    """).SingleAsync(token) == 3, token);
                Assert.Equal(saturated + 1, await AwaitingAsync());

                await workers[2].StartAsync(token);
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventKind=1 AND Status=4
                    """).SingleAsync(token) == fresh + 1, token);
                await WaitUntilUnifiedAsync(async () => await north.Set<UnifiedEffect>().CountAsync(token) == fresh + 3, token);
                Assert.Equal(recoveredMessage, await ReadProbeMessageIdAsync(source, recovery.Id, token));
                Assert.Equal(0, await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages WHERE Status=4
                    """).SingleAsync(token));
            }
            finally
            {
                foreach (IHostedService worker in workers)
                {
                    await worker.StopAsync(CancellationToken.None);
                }
                foreach (IBusControl bus in buses)
                {
                    await bus.StopAsync(CancellationToken.None);
                }
            }

            async Task<int> AwaitingAsync()
            {
                // Observe committed rows without inheriting Serializable from a pooled worker connection.
                await using IDbContextTransaction observation = await source.Database.BeginTransactionAsync(
                    versioned ? IsolationLevel.Snapshot : IsolationLevel.ReadCommitted, token);
                int count = await source.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Status=3 AND EventKind=1
                    """).SingleAsync(token);
                await observation.CommitAsync(token);
                return count;
            }
            static UnifiedProbe NewProbe() => new(Guid.NewGuid(), DateTime.UtcNow, false);
        }, poolConnections: true);
    }
}
