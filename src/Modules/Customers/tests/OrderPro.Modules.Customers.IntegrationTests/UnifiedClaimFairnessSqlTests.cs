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
    public async Task Unified_due_retry_and_expired_claim_make_progress_during_sustained_arrivals(bool inbox)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(55));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            var options = new ModuleMessagingOptions
            {
                FreshHeadStartSeconds = 2, ConfirmationTimeoutSeconds = 180,
                Delivery = new ModuleOutboxOptions { BatchSize = 4, PollMilliseconds = 75, LeaseSeconds = 15, PublishTimeoutSeconds = 3 }
            };
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: options);
            await using ServiceProvider northProvider = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", options: options);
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
            var retry = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var expired = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            UnifiedProbe[] initial = [.. Enumerable.Range(0, 16).Select(_ => new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false))];
            await sourceBus.StartAsync(token);
            await northBus.StartAsync(token);
            try
            {
                foreach (UnifiedProbe fresh in initial)
                {
                    await StageUnifiedProbeAsync(sourceProvider, fresh, ConfirmationMode.None, ["north"], true, token);
                }

                await StageUnifiedProbeAsync(sourceProvider, retry, ConfirmationMode.InboxPersisted, ["north"], true, token);
                await StageUnifiedProbeAsync(sourceProvider, expired, ConfirmationMode.InboxPersisted, ["north"], true, token);

                if (inbox)
                {
                    await sourceWorker.StartAsync(token);
                    await WaitUntilUnifiedAsync(async () => await north.Database.SqlQueryRaw<int>("""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE Status=0
                        """).SingleAsync(token) == initial.Length + 2, token);
                    await north.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedNorth.InboxMessages SET Status=2, AttemptCount=1,
                            NextAttemptAtUtc=DATEADD(second,-20,SYSUTCDATETIME()) WHERE EventId={retry.Id};
                        UPDATE UnifiedNorth.InboxMessages SET Status=1, AttemptCount=1, LeaseId=NEWID(),
                            LeaseUntilUtc=DATEADD(second,-10,SYSUTCDATETIME()), OccurredOnUtc=DATEADD(second,-15,SYSUTCDATETIME())
                            WHERE EventId={expired.Id};
                        """, token);
                }
                else
                {
                    await source.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.OutboxMessages SET Status=5, AttemptCount=1,
                            NextAttemptAtUtc=DATEADD(second,-20,SYSUTCDATETIME()) WHERE EventId={retry.Id};
                        UPDATE UnifiedSource.OutboxMessages SET Status=1, AttemptCount=1, LeaseId=NEWID(),
                            LeaseUntilUtc=DATEADD(second,-10,SYSUTCDATETIME()), OccurredOnUtc=DATEADD(second,-15,SYSUTCDATETIME())
                            WHERE EventId={expired.Id};
                        """, token);
                }

                Task producer = ProduceFairnessTrafficAsync(sourceProvider, token);
                if (!inbox)
                {
                    await sourceWorker.StartAsync(token);
                }

                await northWorker.StartAsync(token);
                await producer;
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId IN ({retry.Id},{expired.Id}) AND Status=4
                    """).SingleAsync(token) == 2, token);
                await WaitUntilUnifiedAsync(() => north.Set<UnifiedEffect>().AnyAsync(row => row.Id == initial[0].Id, token), token);

                DateTime[] attempted = inbox
                    ? [.. await north.Database.SqlQuery<DateTime>($"""
                        SELECT LastAttemptAtUtc AS [Value] FROM UnifiedNorth.InboxMessages
                        WHERE EventId IN ({retry.Id},{expired.Id},{initial[0].Id}) ORDER BY LastAttemptAtUtc
                        """).ToListAsync(token)]
                    : [.. await source.Database.SqlQuery<DateTime>($"""
                        SELECT LastAttemptAtUtc AS [Value] FROM UnifiedSource.OutboxMessages
                        WHERE EventId IN ({retry.Id},{expired.Id},{initial[0].Id}) ORDER BY LastAttemptAtUtc
                        """).ToListAsync(token)];
                DateTime freshTime = inbox
                    ? await north.Database.SqlQuery<DateTime>($"""
                        SELECT LastAttemptAtUtc AS [Value] FROM UnifiedNorth.InboxMessages WHERE EventId={initial[0].Id}
                        """).SingleAsync(token)
                    : await source.Database.SqlQuery<DateTime>($"""
                        SELECT LastAttemptAtUtc AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId={initial[0].Id}
                        """).SingleAsync(token);
                Assert.Equal(3, attempted.Length);
                Assert.True(attempted[1] < freshTime);
                Assert.Equal(2, await north.Set<UnifiedEffect>().CountAsync(row => row.Id == retry.Id || row.Id == expired.Id, token));
            }
            finally
            {
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    private static async Task ProduceFairnessTrafficAsync(ServiceProvider source, CancellationToken ct)
    {
        for (int index = 0; index < 24; index++)
        {
            await StageUnifiedProbeAsync(source, new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false),
                ConfirmationMode.None, ["north"], true, ct);
            await Task.Delay(15, ct);
        }
    }
}
