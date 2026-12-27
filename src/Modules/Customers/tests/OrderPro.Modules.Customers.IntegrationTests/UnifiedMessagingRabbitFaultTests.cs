using System.Diagnostics;
using System.Globalization;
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
    [InlineData("restart", false)]
    [InlineData("unroutable", false)]
    [InlineData("restart", true)]
    public async Task Unified_retries_when_rabbitmq_is_disconnected_or_the_queue_is_unroutable(string phase, bool fast)
    {
        Uri rabbit = GetOutageRabbit();
        Uri management = GetOutageManagement();
        string? container = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ_CONTAINER");
        Assert.SkipWhen(phase == "restart" && string.IsNullOrWhiteSpace(container), "Requires the disposable RabbitMQ container name.");
        if (phase == "restart")
        {
            Assert.StartsWith("orderpro-16560-", container, StringComparison.Ordinal);
            Assert.Equal(27, container!.Length);
            string mapped = await RunOutageDockerAsync(TestContext.Current.CancellationToken, "port", container, "5672/tcp");
            Assert.Equal("127.0.0.1:" + rabbit.Port.ToString(CultureInfo.InvariantCulture), mapped.Trim());
        }

        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(75));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            var options = new ModuleMessagingOptions
            {
                ProcessConfirmationsOnReceive = fast,
                ConfirmationTimeoutSeconds = 6,
                Delivery = new ModuleOutboxOptions
                {
                    BatchSize = 4, PollMilliseconds = 75, MaxAttempts = 10, LeaseSeconds = 10,
                    PublishTimeoutSeconds = 3, InitialRetryMilliseconds = 1500, MaxRetryMilliseconds = 2500
                }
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
            await sourceBus.StartAsync(token);
            await northBus.StartAsync(token);
            var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var send = new PauseBeforeRabbitWrite(probe.Id, token);
            ConnectHandle observer = sourceBus.ConnectSendObserver(send);
            bool needsBrokerRestore = false;
            try
            {
                var warmUp = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                await StageUnifiedProbeAsync(sourceProvider, warmUp, ConfirmationMode.None, ["north"], true, token);
                await sourceWorker.StartAsync(token);
                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE EventId={warmUp.Id}
                    """).SingleAsync(token) == 1, token);
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid originalMessage = await ReadProbeMessageIdAsync(source, probe.Id, token);
                await send.Entered.Task.WaitAsync(token);
                if (phase == "restart")
                {
                    needsBrokerRestore = true;
                    await RunOutageDockerAsync(token, "stop", "--timeout", "1", container!);
                }
                else
                {
                    await northBus.StopAsync(token);
                    using HttpClient client = CreateRabbitManagementClient(management, rabbit);
                    string path = $"api/queues/{Uri.EscapeDataString(rabbit.AbsolutePath.Trim('/'))}/orderpro-module-north";
                    using HttpResponseMessage deleted = await client.DeleteAsync(path, token);
                    deleted.EnsureSuccessStatusCode();
                }

                send.Release.TrySetResult();
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE Id={originalMessage} AND Status=5 AND PublishedAtUtc IS NULL AND Error IS NOT NULL
                    """).SingleAsync(token) == 1, token);

                if (phase == "restart")
                {
                    await RunOutageDockerAsync(token, "start", container!);
                    needsBrokerRestore = false;
                    IHostedService northWorker = GetOutageWorker(northProvider);
                    try
                    {
                        await northWorker.StartAsync(token);
                        await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                        if (fast)
                        {
                            Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                                SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages
                                WHERE CausationId={originalMessage} AND HandlerKey=N'orderpro.inbox-persisted'
                                    AND Status=3 AND ProcessedOnUtc IS NOT NULL AND AttemptCount=0
                                """).SingleAsync(token));
                        }
                    }
                    finally
                    {
                        await northWorker.StopAsync(CancellationToken.None);
                    }
                }
                else
                {
                    await using ServiceProvider restart = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", options: options);
                    IBusControl restartBus = restart.GetRequiredService<IBusControl>();
                    IHostedService restartWorker = GetOutageWorker(restart);
                    await restartBus.StartAsync(token);
                    try
                    {
                        await restartWorker.StartAsync(token);
                        await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                    }
                    finally
                    {
                        await restartWorker.StopAsync(CancellationToken.None);
                        await restartBus.StopAsync(CancellationToken.None);
                    }
                }
            }
            finally
            {
                send.Release.TrySetResult();
                observer.Disconnect();
                if (needsBrokerRestore)
                {
                    await RunOutageDockerAsync(CancellationToken.None, "start", container!);
                }

                await sourceWorker.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
            }
        });
    }

    [Fact]
    public async Task Unified_regenerates_a_confirmation_purged_from_the_real_broker()
    {
        Uri rabbit = GetOutageRabbit();
        Uri management = GetOutageManagement();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(60));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            await using ServiceProvider sourceProvider = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", receive: false);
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
            await northBus.StartAsync(token);
            try
            {
                var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid originalMessage = await ReadProbeMessageIdAsync(source, probe.Id, token);
                await sourceWorker.StartAsync(token);
                await northWorker.StartAsync(token);
                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventId={probe.Id} AND EventKind=2 AND Status=2
                    """).SingleAsync(token) == 1, token);
                await sourceWorker.StopAsync(token);
                await PurgeOutageQueueAsync(management, rabbit, "orderpro-module-source", expectedCount: 1, token);
                Assert.Equal(0, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages WHERE EventId={probe.Id}
                    """).SingleAsync(token));

                await using ServiceProvider restart = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source");
                IBusControl restartBus = restart.GetRequiredService<IBusControl>();
                IHostedService restartWorker = GetOutageWorker(restart);
                await restartBus.StartAsync(token);
                try
                {
                    await restartWorker.StartAsync(token);
                    await WaitForRecoveredProbeAsync(source, north, probe.Id, originalMessage, token);
                    Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages
                        WHERE EventId={probe.Id} AND EventKind=2 AND ConfirmationAttemptCount=1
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
                await sourceWorker.StopAsync(CancellationToken.None);
                await northWorker.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private static Uri GetOutageManagement()
    {
        string? address = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ_MANAGEMENT");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(address), "Requires management access to the disposable RabbitMQ broker.");
        var management = new Uri(address);
        Assert.True(management.IsLoopback);
        return management;
    }

    private static async Task<string> RunOutageDockerAsync(CancellationToken ct, params string[] args)
    {
        var start = new ProcessStartInfo("docker") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using Process child = Process.Start(start) ?? throw new InvalidOperationException("Docker CLI could not start.");
        string output = await child.StandardOutput.ReadToEndAsync(ct);
        await child.WaitForExitAsync(ct);
        Assert.Equal(0, child.ExitCode);
        return output;
    }

    private sealed class PauseBeforeRabbitWrite(Guid eventId, CancellationToken ct) : ISendObserver
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PreSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope envelope && envelope.EventId == eventId && Entered.TrySetResult())
            {
                await Release.Task.WaitAsync(ct);
            }
        }

        public Task PostSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;
        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }
}
