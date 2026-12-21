using System.Data.Common;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_claims_work_on_a_pooled_sql_session_inheriting_serializable_isolation()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            CancellationToken token = timeout.Token;
            var connection = new SqlConnectionStringBuilder(GetOutageConnection(owner))
            {
                Pooling = true, MaxPoolSize = 6
            };
            var previousSerializableSession = new InheritedSerializableSession();
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection.ConnectionString,
                rabbit, "source", previousSerializableSession);
            await using ServiceProvider northProvider = CreateOutageProvider<UnifiedNorth>(connection.ConnectionString,
                rabbit, "north", previousSerializableSession);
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
            await northBus.StartAsync(token);
            try
            {
                var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid original = await ReadProbeMessageIdAsync(source, probe.Id, token);
                await sourceWorker.StartAsync(token);
                await northWorker.StartAsync(token);
                await WaitForRecoveredProbeAsync(source, north, probe.Id, original, token);
            }
            finally
            {
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                using var pool = new SqlConnection(connection.ConnectionString);
                SqlConnection.ClearPool(pool);
            }
        });
    }

    private sealed class InheritedSerializableSession : DbConnectionInterceptor
    {
        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            // Force the exact server-side state observed when LocalDB returned a pooled connection from the receiver.
            await using DbCommand command = connection.CreateCommand();
            command.CommandText = "SET TRANSACTION ISOLATION LEVEL SERIALIZABLE";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
