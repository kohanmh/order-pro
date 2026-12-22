using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_versions_survive_direct_and_routed_transport_and_recovery_after_upgrade()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, cancellationToken) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            CancellationToken ct = timeout.Token;
            string connection = GetOutageConnection(owner);
            await using ServiceProvider source = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", registerVersionTwo: true);
            await using ServiceProvider legacy = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", receive: false);
            await using ServiceProvider upgraded = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", registerVersionTwo: true);
            await using AsyncServiceScope sourceScope = source.CreateAsyncScope();
            await using AsyncServiceScope destinationScope = upgraded.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, ct);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(destinationScope.ServiceProvider, ct);
            MessagingTestDb<UnifiedNorth> db = destinationScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();

            IBusControl sourceBus = source.GetRequiredService<IBusControl>();
            IBusControl destinationBus = upgraded.GetRequiredService<IBusControl>();
            IHostedService publisherWorker = GetOutageWorker(source);
            IHostedService legacyWorker = GetOutageWorker(legacy);
            IHostedService upgradedWorker = GetOutageWorker(upgraded);
            await destinationBus.StartAsync(ct);
            await sourceBus.StartAsync(ct);
            try
            {
                var pending = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                var direct = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                var routed = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                var malformed = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                var unsupported = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);

                await sourceBus.Publish(pending, send => send.MessageId = pending.Id, ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, pending.Id, 1, status: 0, ct) == 1, ct);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedNorth.InboxMessages SET NextAttemptAtUtc=DATEADD(hour,1,SYSUTCDATETIME()) WHERE EventId={pending.Id}
                    """, ct);

                ITransactionalEventPublisher<UnifiedSource> publisher = sourceScope.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<UnifiedSource>>();
                await publisher.PublishAsync(direct, new EventDeliveryOptions { ContractVersion = 2 }, ct);
                await publisher.PublishAsync(routed, new EventDeliveryOptions
                {
                    ContractVersion = 2, TargetModules = ["north"], ConfirmationMode = ConfirmationMode.InboxPersisted
                }, ct);
                await sourceScope.ServiceProvider.GetRequiredService<IUnifiedUnitOfWork<UnifiedSource>>().SaveChangesAsync(ct);
                await publisherWorker.StartAsync(ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, direct.Id, 2, status: 0, ct) == 1, ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, routed.Id, 2, status: 0, ct) == 1, ct);

                // An older processor shares the Inbox during rollout but must never dispatch v2 to its v1 handler.
                await legacyWorker.StartAsync(ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, direct.Id, 2, status: 4, ct) == 1, ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, routed.Id, 2, status: 4, ct) == 1, ct);
                await legacyWorker.StopAsync(CancellationToken.None);
                Assert.False(await db.Set<UnifiedEffect>().AnyAsync(row => row.Id == direct.Id || row.Id == routed.Id, ct));

                UnifiedMessagingRecovery<MessagingTestDb<UnifiedNorth>> recovery =
                    destinationScope.ServiceProvider.GetRequiredService<UnifiedMessagingRecovery<MessagingTestDb<UnifiedNorth>>>();
                Guid[] deadLetters = [.. await db.Database.SqlQuery<Guid>($"""
                    SELECT Id AS [Value] FROM UnifiedNorth.InboxMessages
                    WHERE EventId IN ({direct.Id},{routed.Id}) AND Status=4 AND ContractVersion=2
                    """).ToListAsync(ct)];
                Assert.Equal(2, deadLetters.Length);
                foreach (Guid id in deadLetters)
                {
                    Assert.True(await recovery.RequeueDeadLetterAsync(id, Guid.NewGuid(), outbox: false, ct));
                }

                var faults = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var faultObserver = new VersionFaultObserver([malformed.Id, unsupported.Id, direct.Id], faults);
                ConnectHandle faultHandle = destinationBus.ConnectConsumeObserver(faultObserver);
                try
                {
                    await sourceBus.Publish(malformed, send =>
                    {
                        send.MessageId = malformed.Id;
                        send.Headers.Set("OrderPro-Contract-Version", "2-invalid");
                    }, ct);
                    await sourceBus.Publish(unsupported, send =>
                    {
                        send.MessageId = unsupported.Id;
                        send.Headers.Set("OrderPro-Contract-Version", "3");
                    }, ct);
                    await sourceBus.Publish(direct, send =>
                    {
                        send.MessageId = direct.Id;
                        send.Headers.Set("OrderPro-Contract-Version", "1");
                    }, ct);
                    await faults.Task.WaitAsync(ct);
                }
                finally
                {
                    faultHandle.Disconnect();
                }

                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedNorth.InboxMessages SET NextAttemptAtUtc=NULL WHERE EventId={pending.Id} AND ContractVersion=1
                    """, ct);
                await upgradedWorker.StartAsync(ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, pending.Id, 1, status: 3, ct) == 1, ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, direct.Id, 2, status: 3, ct) == 1, ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, routed.Id, 2, status: 3, ct) == 1, ct);
                MessagingTestDb<UnifiedSource> sourceDb = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
                await WaitUntilUnifiedAsync(async () => await sourceDb.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE EventId={routed.Id} AND ContractVersion=2 AND Status=4 AND TargetModule=N'north'
                    """).SingleAsync(ct) == 1, ct);
                Assert.Equal(3, await db.Set<UnifiedEffect>().CountAsync(ct));
                Assert.Equal(0, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages
                    WHERE MessageId={direct.Id} AND ContractVersion<>2
                    """).SingleAsync(ct));
            }
            finally
            {
                await upgradedWorker.StopAsync(CancellationToken.None);
                await legacyWorker.StopAsync(CancellationToken.None);
                await publisherWorker.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                await destinationBus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unified_inbox_rejects_a_persisted_contract_mismatch(bool changeVersion)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, cancellationToken) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(20));
            CancellationToken ct = deadline.Token;
            string connection = GetOutageConnection(owner);
            await using ServiceProvider source = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source");
            await using ServiceProvider receiver = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north");
            await using AsyncServiceScope sourceScope = source.CreateAsyncScope();
            await using AsyncServiceScope receiverScope = receiver.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, ct);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(receiverScope.ServiceProvider, ct);
            MessagingTestDb<UnifiedNorth> db = receiverScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
            IBusControl sourceBus = source.GetRequiredService<IBusControl>();
            IBusControl receiverBus = receiver.GetRequiredService<IBusControl>();
            IHostedService publisher = GetOutageWorker(source);
            IHostedService processor = GetOutageWorker(receiver);
            await receiverBus.StartAsync(ct);
            await sourceBus.StartAsync(ct);
            try
            {
                var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                await StageUnifiedProbeAsync(source, probe, ConfirmationMode.None, ["north"], true, ct);
                await publisher.StartAsync(ct);
                await WaitUntilUnifiedAsync(async () => await ReadVersionedInboxCountAsync(db, probe.Id, 1, status: 0, ct) == 1, ct);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedNorth.InboxMessages
                    SET ContractVersion=CASE WHEN {changeVersion} = 1 THEN 99 ELSE ContractVersion END,
                        Type=CASE WHEN {changeVersion} = 0 THEN N'urn:message:tests:unknown' ELSE Type END
                    WHERE EventId={probe.Id}
                    """, ct);
                await processor.StartAsync(ct);
                await WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE EventId={probe.Id} AND Status IN (3,4)
                    """).SingleAsync(ct) == 1, ct);
                Assert.Equal(1, await ReadVersionedInboxCountAsync(db, probe.Id, changeVersion ? 99 : 1, status: 4, ct));
                Assert.False(await db.Set<UnifiedEffect>().AnyAsync(row => row.Id == probe.Id, ct));
            }
            finally
            {
                await processor.StopAsync(CancellationToken.None);
                await publisher.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                await receiverBus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    private static Task<int> ReadVersionedInboxCountAsync(MessagingTestDb<UnifiedNorth> db, Guid id, int version, int status, CancellationToken ct) =>
        db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages
            WHERE EventId={id} AND ContractVersion={version} AND Status={status} AND HandlerKey=N'probe.v1'
            """).SingleAsync(ct);

    private sealed class VersionFaultObserver(Guid[] expected, TaskCompletionSource faults) : IConsumeObserver
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, byte> failures = new();

        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task PostConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task ConsumeFault<T>(ConsumeContext<T> context, Exception exception) where T : class
        {
            if (context.Message is UnifiedProbe probe && expected.Contains(probe.Id)
                && failures.TryAdd(probe.Id, 0) && failures.Count == expected.Length)
            {
                faults.TrySetResult();
            }

            return Task.CompletedTask;
        }
    }

    internal sealed class VersionTwoProbeHandler<TModule>(
        MessagingTestDb<TModule> db, IUnifiedUnitOfWork<TModule> unitOfWork) : IntegrationEventHandler<UnifiedProbe>
    {
        public override Task Handle(UnifiedProbe integrationEvent, CancellationToken cancellationToken = default)
        {
            db.Add(new UnifiedEffect(integrationEvent.Id));
            return unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
