using System.Collections.Concurrent;
using System.Text.Json.Nodes;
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
    public async Task Unified_confirmation_is_monotonic_and_conflicting_identity_cannot_pin_a_valid_delivery(bool deadLetter)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(95));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            var options = new ModuleMessagingOptions
            {
                ConfirmationTimeoutSeconds = 120, Delivery = new ModuleOutboxOptions
                {
                    BatchSize = 4, MaxAttempts = 5, LeaseSeconds = 80, PublishTimeoutSeconds = 65, PollMilliseconds = 75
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
            IHostedService northWorker = GetOutageWorker(northProvider);
            var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
            var pause = new HoldFirstConfirmation(probe.Id, token);
            var faults = new ConfirmationFaults();
            ConnectHandle sendHandle = northBus.ConnectSendObserver(pause);
            ConnectHandle consumeHandle = sourceBus.ConnectConsumeObserver(faults);
            await sourceBus.StartAsync(token);
            await northBus.StartAsync(token);
            try
            {
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                Guid original = await ReadProbeMessageIdAsync(source, probe.Id, token);
                await sourceWorker.StartAsync(token);
                await northWorker.StartAsync(token);
                ModuleMessageEnvelope confirmation = await pause.Entered.Task.WaitAsync(token);
                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={original} AND Status=3
                    """).SingleAsync(token) == 1, token);

                ISendEndpoint endpoint = await northBus.GetSendEndpoint(new Uri("queue:orderpro-module-source"));
                var conflictingEvent = Guid.NewGuid();
                JsonObject body = JsonNode.Parse(confirmation.Content)!.AsObject();
                body["eventId"] = conflictingEvent;
                ModuleMessageEnvelope[] rejected =
                [
                    confirmation with { TargetModule = "south" },
                    confirmation with { SourceModule = "south" },
                    confirmation with { MessageId = Guid.NewGuid() },
                    confirmation with { EventId = conflictingEvent, Content = body.ToJsonString() },
                    confirmation with { ConfirmationMode = ConfirmationMode.InboxPersisted }
                ];
                await Task.WhenAll(rejected.Select(candidate => SendConfirmationAsync(endpoint, candidate, token)));
                await WaitUntilUnifiedAsync(() => Task.FromResult(rejected.All(faults.Rejected.ContainsKey)), token);
                Assert.Equal(0, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages WHERE MessageId={confirmation.MessageId}
                    """).SingleAsync(token));

                if (deadLetter)
                {
                    await source.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.OutboxMessages
                        SET AttemptCount={options.Delivery.MaxAttempts}, NextAttemptAtUtc=DATEADD(hour,1,SYSUTCDATETIME())
                        WHERE Id={original} AND Status=3
                        """, token);
                    await using ServiceProvider maintenance = CreateOutageProvider<UnifiedSource>(connection, rabbit, "source", options: options, receive: false);
                    IHostedService maintenanceWorker = GetOutageWorker(maintenance);
                    await maintenanceWorker.StartAsync(token);
                    try
                    {
                        await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                            SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                            WHERE Id={original} AND Status=6 AND DeadLetteredAtUtc IS NOT NULL
                            """).SingleAsync(token) == 1, token);
                    }
                    finally
                    {
                        await maintenanceWorker.StopAsync(CancellationToken.None);
                    }

                    UnifiedMessagingRecovery<MessagingTestDb<UnifiedSource>> recovery =
                        sourceScope.ServiceProvider.GetRequiredService<UnifiedMessagingRecovery<MessagingTestDb<UnifiedSource>>>();
                    var operation = Guid.NewGuid();
                    Task<bool> requeue = recovery.RequeueDeadLetterAsync(original, operation, outbox: true, token);
                    await Task.WhenAll(requeue, SendConfirmationDuplicatesAsync(endpoint, confirmation, token));
                    Assert.False(await recovery.RequeueDeadLetterAsync(original, operation, outbox: true, token));
                }
                else
                {
                    await using IDbContextTransaction transition = await source.Database.BeginTransactionAsync(token);
                    Assert.Equal(1, await source.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.OutboxMessages SET Status=5, Error=N'FixtureRetry',
                            NextAttemptAtUtc=DATEADD(hour,1,SYSUTCDATETIME()) WHERE Id={original} AND Status=3
                        """, token));
                    await SendConfirmationDuplicatesAsync(endpoint, confirmation, token);
                    await transition.CommitAsync(token);
                }

                pause.Release.TrySetResult();
                await WaitForRecoveredProbeAsync(source, north, probe.Id, original, token);
                if (deadLetter)
                {
                    UnifiedMessagingRecovery<MessagingTestDb<UnifiedSource>> recovery =
                        sourceScope.ServiceProvider.GetRequiredService<UnifiedMessagingRecovery<MessagingTestDb<UnifiedSource>>>();
                    Assert.False(await recovery.RequeueDeadLetterAsync(original, Guid.NewGuid(), outbox: true, token));
                }
                Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages
                    WHERE MessageId={confirmation.MessageId} AND Status=3
                    """).SingleAsync(token));
                Assert.Equal(0, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId={probe.Id} AND EventKind=2
                    """).SingleAsync(token));
                Assert.Equal(deadLetter ? 1 : 0, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE Id={original} AND Status=4 AND DeadLetteredAtUtc IS NOT NULL AND Error IS NULL
                    """).SingleAsync(token));
            }
            finally
            {
                pause.Release.TrySetResult();
                sendHandle.Disconnect();
                consumeHandle.Disconnect();
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private static Task SendConfirmationAsync(ISendEndpoint endpoint, ModuleMessageEnvelope envelope, CancellationToken ct) =>
        endpoint.Send(envelope, context => context.MessageId = envelope.MessageId, ct);

    private static Task SendConfirmationDuplicatesAsync(ISendEndpoint endpoint, ModuleMessageEnvelope envelope, CancellationToken ct) =>
        Task.WhenAll(SendConfirmationAsync(endpoint, envelope, ct), SendConfirmationAsync(endpoint, envelope, ct));

    private sealed class HoldFirstConfirmation(Guid eventId, CancellationToken ct) : ISendObserver
    {
        internal TaskCompletionSource<ModuleMessageEnvelope> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PreSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope { SourceModule: "north", Contract: "orderpro:inbox-persisted:v1" } message
                && message.EventId == eventId && Entered.TrySetResult(message))
            {
                await Release.Task.WaitAsync(ct);
            }
        }

        public Task PostSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;
        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private sealed class ConfirmationFaults : IConsumeObserver
    {
        internal ConcurrentDictionary<ModuleMessageEnvelope, byte> Rejected { get; } = new();

        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;
        public Task PostConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;

        public Task ConsumeFault<T>(ConsumeContext<T> context, Exception exception) where T : class
        {
            if (context.Message is ModuleMessageEnvelope message)
            {
                Rejected.TryAdd(message, 0);
            }

            return Task.CompletedTask;
        }
    }
}
