using System.Data.Common;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData("before-inbox")]
    [InlineData("during-business")]
    [InlineData("expired-business-lease")]
    public async Task Unified_retries_sql_faults_without_duplicate_or_stale_business_commits(string phase)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(65));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var offline = new AwaitSqlConnectionFailure();
            var pause = new HoldFirstBusinessSave(probe.Id);
            IInterceptor interceptor = phase == "before-inbox" ? offline : pause;

            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source");
            await using ServiceProvider northProvider = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", interceptor);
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
            await sourceBus.StartAsync(token);
            try
            {
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid originalMessage = await ReadProbeMessageIdAsync(source, probe.Id, token);
                await sourceWorker.StartAsync(token);
                if (phase == "before-inbox")
                {
                    await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={originalMessage} AND Status=3
                        """).SingleAsync(token) == 1, token);
                    await SetOutageDatabaseOnlineAsync(connection, online: false, token);
                    try
                    {
                        await northBus.StartAsync(token);
                        await offline.Failed.Task.WaitAsync(token);
                    }
                    finally
                    {
                        await SetOutageDatabaseOnlineAsync(connection, online: true, CancellationToken.None);
                    }

                    await northWorker.StartAsync(token);
                }
                else
                {
                    await northBus.StartAsync(token);
                    await northWorker.StartAsync(token);
                    await pause.Staged.Task.WaitAsync(token);
                    if (phase == "during-business")
                    {
                        await SetOutageDatabaseOnlineAsync(connection, online: false, token);
                        try
                        {
                            pause.Release.TrySetResult();
                            await using var unavailable = new SqlConnection(connection);
                            await Assert.ThrowsAsync<SqlException>(() => unavailable.OpenAsync(token));
                        }
                        finally
                        {
                            await SetOutageDatabaseOnlineAsync(connection, online: true, CancellationToken.None);
                        }
                    }
                    else
                    {
                        await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WITH (READUNCOMMITTED)
                            WHERE MessageId={originalMessage} AND Status=1 AND LeaseUntilUtc<=SYSUTCDATETIME()
                            """).SingleAsync(token) == 1, token);
                        pause.Release.TrySetResult();
                    }
                }

                await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                if (phase != "before-inbox")
                {
                    Assert.Equal(2, await north.Database.SqlQuery<int>($"""
                        SELECT AttemptCount AS [Value] FROM UnifiedNorth.InboxMessages WHERE MessageId={originalMessage}
                        """).SingleAsync(token));
                }
            }
            finally
            {
                pause.Release.TrySetResult();
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private sealed class AwaitSqlConnectionFailure : DbConnectionInterceptor
    {
        internal TaskCompletionSource Failed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override Task ConnectionFailedAsync(DbConnection connection, ConnectionErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Exception is SqlException)
            {
                Failed.TrySetResult();
            }

            return Task.CompletedTask;
        }
    }

    private sealed class HoldFirstBusinessSave(Guid eventId) : SaveChangesInterceptor
    {
        internal TaskCompletionSource Staged { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<UnifiedEffect>().Any(entry => entry.Entity.Id == eventId) == true
                && Staged.TrySetResult())
            {
                await Release.Task.WaitAsync(cancellationToken);
            }

            return result;
        }
    }
}
