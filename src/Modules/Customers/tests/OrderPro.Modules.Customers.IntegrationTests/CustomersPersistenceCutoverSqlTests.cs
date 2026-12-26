using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Customers_cutover_drains_broker_backlog_once_and_preserves_pending_native_checkpoint()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, cancellationToken) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            CancellationToken ct = timeout.Token;
            await using AsyncServiceScope scope = owner.CreateAsyncScope();
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            await db.Database.EnsureDeletedAsync(ct);
            await db.GetService<IMigrator>().MigrateAsync("20261222115500_CoverUnifiedInboxClaim", ct);
            var checkpoint = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO customers.OutboxState (OutboxId, LockId, Created)
                VALUES ({checkpoint}, {Guid.NewGuid()}, SYSUTCDATETIME())
                """, ct);
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context N'ApproveCustomersMessagingArchive', 1;", ct);
                string archive = await ReadMessagingSqlAsync("archive_review", ct);
                SqlException blocked = await Assert.ThrowsAsync<SqlException>(() => ExecuteMessagingSqlAsync(db, archive, ct));
                Assert.Equal(51002, blocked.Number);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
            var registration = new UserRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(),
                "cutover@example.invalid", "Fixture", "Cutover");

            using ILoggerFactory logging = LoggerFactory.Create(_ => { });
            string instanceId = "persistence-cutover-" + registration.Id.ToString("N");
            string connection = GetOutageConnection(owner);
            using (IHost provisioner = CreateRegistrationReplayHost(connection, rabbit, logging, instanceId))
            {
                await provisioner.StartAsync(ct);
                await provisioner.StopAsync(ct);
            }

            await using ServiceProvider publisher = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", receive: false);
            IBusControl bus = publisher.GetRequiredService<IBusControl>();
            await bus.StartAsync(ct);
            try
            {
                await bus.Publish(registration, send => send.MessageId = registration.Id, ct);
                Assert.False(await db.Set<Customer>().AnyAsync(ct));
                Assert.False(await db.Set<IdempotencyRecord>().AnyAsync(ct));

                using IHost receiver = CreateRegistrationReplayHost(connection, rabbit, logging, instanceId);
                await receiver.StartAsync(ct);
                try
                {
                    await WaitForRegistrationInboxAsync(db, registration.Id, ct);
                    var redelivery = Guid.NewGuid();
                    await bus.Publish(registration, send => send.MessageId = redelivery, ct);
                    await WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM customers.InboxMessages
                        WHERE EventId={registration.Id} AND MessageId={redelivery} AND Status=3
                        """).SingleAsync(ct) == 1, ct);
                    Assert.Equal(1, await db.Set<IdempotencyRecord>().CountAsync(ct));
                    Assert.Equal(1, await db.Set<Customer>().CountAsync(ct));
                    Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM customers.OutboxState
                        WHERE OutboxId={checkpoint} AND Delivered IS NULL
                        """).SingleAsync(ct));
                    Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM customers.InboxState").SingleAsync(ct));
                }
                finally
                {
                    await receiver.StopAsync(CancellationToken.None);
                }
            }
            finally
            {
                await bus.StopAsync(CancellationToken.None);
            }
        });
    }

    [Fact]
    public async Task Unified_scheduled_delivery_survives_stop_and_keeps_the_original_message_id()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, cancellationToken) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            CancellationToken ct = timeout.Token;
            string connection = GetOutageConnection(owner);
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source");
            await using ServiceProvider receiverProvider = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north");
            await using AsyncServiceScope sourceScope = sourceProvider.CreateAsyncScope();
            await using AsyncServiceScope receiverScope = receiverProvider.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, ct);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(receiverScope.ServiceProvider, ct);
            MessagingTestDb<UnifiedSource> source = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            MessagingTestDb<UnifiedNorth> receiver = receiverScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
            var scheduled = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var immediate = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            await StageUnifiedProbeAsync(sourceProvider, scheduled, ConfirmationMode.InboxPersisted, ["north"], true, ct);
            await StageUnifiedProbeAsync(sourceProvider, immediate, ConfirmationMode.InboxPersisted, ["north"], true, ct);
            Guid original = await ReadProbeMessageIdAsync(source, scheduled.Id, ct);
            Guid control = await ReadProbeMessageIdAsync(source, immediate.Id, ct);
            await source.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE UnifiedSource.OutboxMessages SET NextAttemptAtUtc=DATEADD(hour,1,SYSUTCDATETIME())
                WHERE Id={original}
                """, ct);

            IBusControl sourceBus = sourceProvider.GetRequiredService<IBusControl>();
            IBusControl receiverBus = receiverProvider.GetRequiredService<IBusControl>();
            IHostedService first = GetOutageWorker(sourceProvider);
            IHostedService destination = GetOutageWorker(receiverProvider);
            await sourceBus.StartAsync(ct);
            await receiverBus.StartAsync(ct);
            try
            {
                await destination.StartAsync(ct);
                await first.StartAsync(ct);
                await WaitForRecoveredProbeAsync(source, receiver, immediate.Id, control, ct);
                Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE Id={original} AND Status=0 AND AttemptCount=0 AND PublishedAtUtc IS NULL
                    """).SingleAsync(ct));
                await first.StopAsync(ct);
                await source.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedSource.OutboxMessages SET NextAttemptAtUtc=DATEADD(second,-1,SYSUTCDATETIME())
                    WHERE Id={original}
                    """, ct);
                await using ServiceProvider replacement = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", receive: false);
                IBusControl replacementBus = replacement.GetRequiredService<IBusControl>();
                IHostedService next = GetOutageWorker(replacement);
                await replacementBus.StartAsync(ct);
                try
                {
                    await next.StartAsync(ct);
                    await WaitForRecoveredProbeAsync(source, receiver, scheduled.Id, original, ct);
                }
                finally
                {
                    await next.StopAsync(CancellationToken.None);
                    await replacementBus.StopAsync(CancellationToken.None);
                }
            }
            finally
            {
                await first.StopAsync(CancellationToken.None);
                await destination.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                await receiverBus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }
}
