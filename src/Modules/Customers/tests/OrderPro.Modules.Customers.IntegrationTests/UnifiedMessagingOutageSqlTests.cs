using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_recovers_from_a_real_queue_purge_only_when_durable_confirmation_is_required()
    {
        Uri rabbit = GetOutageRabbit();
        Uri management = GetOutageManagement();

        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            CancellationToken token = timeout.Token;
            string connection = GetOutageConnection(owner);
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source");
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
            await sourceBus.StartAsync(token);
            try
            {
                var confirmed = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                var unconfirmed = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                await StageUnifiedProbeAsync(sourceProvider, unconfirmed, ConfirmationMode.None, ["north"], true, token);
                await StageUnifiedProbeAsync(sourceProvider, confirmed, ConfirmationMode.InboxPersisted, ["north"], true, token);
                await sourceWorker.StartAsync(token);
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE EventId={confirmed.Id} AND Status=3 OR EventId={unconfirmed.Id} AND Status=2
                    """).SingleAsync(token) == 2, token);
                Guid originalMessage = await ReadProbeMessageIdAsync(source, confirmed.Id, token);
                await sourceWorker.StopAsync(token);
                await PurgeOutageQueueAsync(management, rabbit, "orderpro-module-north", expectedCount: 2, token);
                Assert.Empty(await north.Set<UnifiedEffect>().ToListAsync(token));

                try
                {
                    await northBus.StartAsync(token);
                    await northWorker.StartAsync(token);
                    // A fresh host instance restarts the dispatcher against the same persisted deliveries.
                    await using ServiceProvider restart = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source");
                    IBusControl restartBus = restart.GetRequiredService<IBusControl>();
                    IHostedService restartWorker = GetOutageWorker(restart);
                    await sourceBus.StopAsync(token);
                    await restartBus.StartAsync(token);
                    try
                    {
                        await restartWorker.StartAsync(token);
                        await WaitForRecoveredProbeAsync(source, north, confirmed.Id, originalMessage, token);
                        Assert.Equal(0, await north.Database.SqlQuery<int>($"""
                            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE EventId={unconfirmed.Id}
                            """).SingleAsync(token));
                        Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                            SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                            WHERE EventId={unconfirmed.Id} AND Status=2 AND ConfirmationAttemptCount=0
                            """).SingleAsync(token));
                    }
                    finally
                    {
                        await restartWorker.StopAsync(CancellationToken.None);
                        await restartBus.StopAsync(CancellationToken.None);
                    }
                }
                finally
                {
                    await northWorker.StopAsync(CancellationToken.None);
                    await northBus.StopAsync(CancellationToken.None);
                }
            }
            finally
            {
                await sourceWorker.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    [Fact]
    public async Task Unified_recovers_with_the_same_message_after_sql_goes_offline_between_publish_and_status_update()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(65));
            CancellationToken token = timeout.Token;
            string connection = GetOutageConnection(owner);
            var offline = new AwaitSqlConnectionFailure();
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", offline);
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
            await sourceBus.StartAsync(token);
            var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var pause = new PauseUnifiedPublish(probe.Id, token);
            ConnectHandle observer = sourceBus.ConnectSendObserver(pause);
            try
            {
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                await sourceWorker.StartAsync(token);
                await pause.BrokerAccepted.Task.WaitAsync(token);
                Guid originalMessage = await ReadProbeMessageIdAsync(source, probe.Id, token);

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

                await northBus.StartAsync(token);
                await northWorker.StartAsync(token);
                await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE EventId={probe.Id}
                    """).SingleAsync(token));
            }
            finally
            {
                pause.Release.TrySetResult();
                observer.Disconnect();
                await sourceWorker.StopAsync(CancellationToken.None);
                await northWorker.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private static Uri GetOutageRabbit()
    {
        string? endpoint = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ_OUTAGE");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), "Requires a disposable RabbitMQ vhost.");
        var rabbit = new Uri(endpoint);
        Assert.True(rabbit.IsLoopback);
        Assert.Equal("/orderpro16560", rabbit.AbsolutePath);
        return rabbit;
    }

    private static string GetOutageConnection(ServiceProvider provider)
    {
        using IServiceScope scope = provider.CreateScope();
        return scope.ServiceProvider
            .GetRequiredService<Infrastructure.Database.CustomersDbContext>().Database.GetConnectionString()!;
    }

    private static ServiceProvider CreateOutageProvider<TModule>(string connection, Uri rabbit, string module, IInterceptor? interceptor = null,
        ModuleMessagingOptions? options = null, bool receive = true, bool registerVersionTwo = false)
    {
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddDbContext<Infrastructure.Database.CustomersDbContext>(options => options.UseSqlServer(connection));
        AddUnifiedFixture<TModule>(services, module, interceptor, options, registerVersionTwo);
        services.AddMassTransit(registration =>
        {
            if (receive)
            {
                registration.AddModuleEnvelopeConsumer<MessagingTestDb<TModule>, IUnifiedUnitOfWork<TModule>>(module);
                if (registerVersionTwo && module == "north")
                {
                    registration.AddModuleContractConsumer<MessagingTestDb<TModule>, IUnifiedUnitOfWork<TModule>, UnifiedProbe>(
                        "versioned-probe", $"-{Guid.NewGuid():N}");
                }
            }
            registration.UsingRabbitMq((context, bus) =>
            {
                string[] credentials = rabbit.UserInfo.Split(':', 2);
                bus.Host(rabbit.Host, (ushort)rabbit.Port, rabbit.AbsolutePath.Trim('/'), auth =>
                {
                    auth.Username(Uri.UnescapeDataString(credentials[0]));
                    auth.Password(Uri.UnescapeDataString(credentials[1]));
                    auth.PublisherConfirmation = true;
                });
                bus.ConfigureEndpoints(context);
            });
        });
        return services.BuildServiceProvider();
    }

    private static IHostedService GetOutageWorker(ServiceProvider provider) =>
        Assert.Single(provider.GetServices<IHostedService>(),
            worker => worker.GetType().Name.StartsWith("UnifiedMessagingWorker", StringComparison.Ordinal));

    private static Task<Guid> ReadProbeMessageIdAsync(MessagingTestDb<UnifiedSource> source, Guid eventId, CancellationToken ct) =>
        source.Database.SqlQuery<Guid>($"""
            SELECT Id AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId={eventId}
            """).SingleAsync(ct);

    private static async Task WaitForRecoveredProbeAsync(MessagingTestDb<UnifiedSource> source,
        MessagingTestDb<UnifiedNorth> north, Guid eventId, Guid originalMessage, CancellationToken ct)
    {
        await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={originalMessage} AND EventId={eventId} AND Status=4
            """).SingleAsync(ct) == 1, ct);
        await WaitUntilUnifiedAsync(() => north.Set<UnifiedEffect>().AnyAsync(row => row.Id == eventId, ct), ct);
        Assert.Equal(1, await north.Set<UnifiedEffect>().CountAsync(row => row.Id == eventId, ct));
        Assert.Equal(1, await north.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages
            WHERE MessageId={originalMessage} AND EventId={eventId} AND Status=3
            """).SingleAsync(ct));
    }

    private static async Task PurgeOutageQueueAsync(Uri management, Uri rabbit, string queue, int expectedCount, CancellationToken ct)
    {
        string vhost = Uri.EscapeDataString(rabbit.AbsolutePath.Trim('/'));
        using var client = new HttpClient { BaseAddress = management };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.UnescapeDataString(rabbit.UserInfo))));
        string path = $"api/queues/{vhost}/{Uri.EscapeDataString(queue)}";
        await WaitUntilUnifiedAsync(async () =>
        {
            using HttpResponseMessage response = await client.GetAsync(path, ct);
            response.EnsureSuccessStatusCode();
            using JsonDocument state = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            return state.RootElement.TryGetProperty("consumers", out JsonElement consumers) && consumers.GetInt32() == 0
                && state.RootElement.TryGetProperty("messages_ready", out JsonElement messages)
                && messages.GetInt32() == expectedCount;
        }, ct);
        using HttpResponseMessage purge = await client.DeleteAsync(path + "/contents", ct);
        purge.EnsureSuccessStatusCode();
    }

    private static async Task SetOutageDatabaseOnlineAsync(string connection, bool online, CancellationToken ct)
    {
        var settings = new SqlConnectionStringBuilder(connection);
        string database = settings.InitialCatalog;
        AssertOutageDatabase(settings);
        settings.InitialCatalog = "master";
        await using var admin = new SqlConnection(settings.ConnectionString);
        await admin.OpenAsync(ct);
        using SqlCommand command = admin.CreateCommand();
#pragma warning disable CA2100 // The database name is restricted to the generated ASCII fixture name above.
        command.CommandText = online
            ? $"ALTER DATABASE [{database}] SET ONLINE;"
            : $"ALTER DATABASE [{database}] SET OFFLINE WITH ROLLBACK IMMEDIATE;";
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(ct);
    }

    private static void AssertOutageDatabase(SqlConnectionStringBuilder settings)
    {
        string database = settings.InitialCatalog;
        const string prefix = "OrderProCommandTest_";
        Assert.StartsWith(prefix, database, StringComparison.Ordinal);
        Assert.True(Guid.TryParseExact(database[prefix.Length..], "N", out _));
        Assert.StartsWith("(localdb)", settings.DataSource, StringComparison.OrdinalIgnoreCase);
    }

    private static HttpClient CreateRabbitManagementClient(Uri management, Uri rabbit)
    {
        var client = new HttpClient { BaseAddress = management };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.UnescapeDataString(rabbit.UserInfo))));
        return client;
    }

}
