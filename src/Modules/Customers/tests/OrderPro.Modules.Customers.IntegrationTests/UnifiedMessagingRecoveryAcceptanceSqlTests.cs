using System.Data;
using System.Data.Common;
using System.Globalization;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
    public async Task Unified_keeps_business_atomic_during_a_sql_deadlock_or_a_broker_restart(bool restartBroker)
    {
        Uri rabbit = GetOutageRabbit();
        string? container = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ_CONTAINER");
        Assert.SkipWhen(restartBroker && string.IsNullOrWhiteSpace(container), "Requires the disposable RabbitMQ container name.");
        if (restartBroker)
        {
            Assert.StartsWith("orderpro-16560-", container, StringComparison.Ordinal);
            Assert.Equal(27, container!.Length);
            string port = await RunOutageDockerAsync(TestContext.Current.CancellationToken, "port", container, "5672/tcp");
            Assert.Equal("127.0.0.1:" + rabbit.Port.ToString(CultureInfo.InvariantCulture), port.Trim());
        }

        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(100));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var pause = new HoldFirstBusinessSave(probe.Id);
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            var deadlock = new CreateBusinessDeadlock(probe.Id, first, second);
            var settings = new ModuleMessagingOptions
            {
                ConfirmationTimeoutSeconds = 30,
                Delivery = new ModuleOutboxOptions { PollMilliseconds = 75, PublishTimeoutSeconds = 3, LeaseSeconds = 55 }
            };

            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: settings);
            await using ServiceProvider northProvider = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north",
                restartBroker ? pause : deadlock, settings);
            await using AsyncServiceScope sourceScope = sourceProvider.CreateAsyncScope();
            await using AsyncServiceScope northScope = northProvider.CreateAsyncScope();
            await CreateUnifiedFixtureAsync<UnifiedSource>(sourceScope.ServiceProvider, token);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(northScope.ServiceProvider, token);
            MessagingTestDb<UnifiedSource> source = sourceScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedSource>>();
            MessagingTestDb<UnifiedNorth> north = northScope.ServiceProvider.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
            north.Set<UnifiedEffect>().AddRange(new UnifiedEffect(first), new UnifiedEffect(second));
            await north.SaveChangesAsync(token);
            IBusControl sourceBus = sourceProvider.GetRequiredService<IBusControl>();
            IBusControl northBus = northProvider.GetRequiredService<IBusControl>();
            IHostedService sourceWorker = GetOutageWorker(sourceProvider);
            IHostedService northWorker = GetOutageWorker(northProvider);
            await sourceBus.StartAsync(token);
            await northBus.StartAsync(token);

            try
            {
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid original = await ReadProbeMessageIdAsync(source, probe.Id, token);
                await sourceWorker.StartAsync(token);
                if (restartBroker)
                {
                    await northWorker.StartAsync(token);
                    await pause.Staged.Task.WaitAsync(token);
                    try
                    {
                        await RunOutageDockerAsync(token, "stop", "--timeout", "1", container!);
                    }
                    finally
                    {
                        await RunOutageDockerAsync(CancellationToken.None, "start", container!);
                        pause.Release.TrySetResult();
                    }
                }
                else
                {
                    await using var blocker = new SqlConnection(connection);
                    await blocker.OpenAsync(token);
                    await using DbTransaction held = await blocker.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
                    await LockBusinessFixtureRowAsync(blocker, held, first, token);
                    await northWorker.StartAsync(token);
                    await deadlock.SecondRowLocked.Task.WaitAsync(token);
                    Task blockSecond = LockBusinessFixtureRowAsync(blocker, held, second, token);
                    deadlock.TryFirstRow.TrySetResult();
                    await blockSecond;
                    await held.RollbackAsync(token);
                    Assert.Equal(1205, await deadlock.SqlError.Task.WaitAsync(token));
                }

                await WaitForRecoveredProbeAsync(source, north, probe.Id, original, token);
                Assert.Equal(restartBroker ? 1 : 2, await north.Database.SqlQuery<int>($"""
                    SELECT AttemptCount AS [Value] FROM UnifiedNorth.InboxMessages WHERE MessageId={original}
                    """).SingleAsync(token));
                Assert.Equal(1, await north.Set<IdempotencyRecord>().CountAsync(row => row.ResourceId == probe.Id, token));
            }
            finally
            {
                pause.Release.TrySetResult();
                deadlock.TryFirstRow.TrySetResult();
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private static async Task LockBusinessFixtureRowAsync(DbConnection connection, DbTransaction transaction, Guid id, CancellationToken ct)
    {
        using var command = (SqlCommand)connection.CreateCommand();
        command.Transaction = (SqlTransaction)transaction;
        command.CommandText = "SELECT Id FROM UnifiedNorth.UnifiedEffect WITH (UPDLOCK,ROWLOCK) WHERE Id=@id";
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        Assert.Equal(id, await command.ExecuteScalarAsync(ct));
    }

    private sealed class CreateBusinessDeadlock(Guid eventId, Guid first, Guid second) : SaveChangesInterceptor
    {
        internal TaskCompletionSource SecondRowLocked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource TryFirstRow { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<int> SqlError { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            DbContext? db = eventData.Context;
            if (SecondRowLocked.Task.IsCompleted || db?.ChangeTracker.Entries<UnifiedEffect>().Any(x => x.Entity.Id == eventId) != true)
            {
                return result;
            }

            await db.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY LOW", cancellationToken);
            DbConnection connection = db.Database.GetDbConnection();
            DbTransaction transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            await LockBusinessFixtureRowAsync(connection, transaction, second, cancellationToken);
            SecondRowLocked.TrySetResult();
            await TryFirstRow.Task.WaitAsync(cancellationToken);
            try
            {
                await LockBusinessFixtureRowAsync(connection, transaction, first, cancellationToken);
            }
            catch (SqlException exception)
            {
                SqlError.TrySetResult(exception.Number);
                throw;
            }

            return result;
        }
    }
}
