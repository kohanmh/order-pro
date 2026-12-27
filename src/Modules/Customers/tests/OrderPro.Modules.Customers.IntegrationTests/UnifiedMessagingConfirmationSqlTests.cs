using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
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
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    public async Task Unified_confirmation_is_monotonic_and_conflicting_identity_cannot_pin_a_valid_delivery(
        bool deadLetter, bool fast, bool existingLease)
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
                ProcessConfirmationsOnReceive = fast,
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
                    confirmation with { ContractVersion = 2 },
                    confirmation with { EventId = conflictingEvent, Content = body.ToJsonString() },
                    confirmation with { ConfirmationMode = ConfirmationMode.InboxPersisted }
                ];
                await Task.WhenAll(rejected.Select(candidate => SendConfirmationAsync(endpoint, candidate, token)));
                await WaitUntilUnifiedAsync(() => Task.FromResult(rejected.All(faults.Rejected.ContainsKey)), token);
                Assert.Equal(0, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages WHERE MessageId={confirmation.MessageId}
                    """).SingleAsync(token));

                if (fast)
                {
                    // Pending is not a sent delivery, even with an otherwise valid receipt.
                    await source.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.OutboxMessages SET Status=0,LeaseUntilUtc=DATEADD(hour,1,SYSUTCDATETIME())
                        WHERE Id={original}
                        """, token);
                    await SendConfirmationAsync(endpoint, confirmation, token);
                    await WaitUntilUnifiedAsync(() => Task.FromResult(faults.Rejected.ContainsKey(confirmation)), token);
                    Assert.False(faults.Accepted.ContainsKey(confirmation));
                    await source.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.OutboxMessages SET Status=3,LeaseUntilUtc=NULL WHERE Id={original}
                        """, token);
                }

                if (existingLease)
                {
                    // This is a receipt left in the Inbox by a legacy receiver and currently owned by its worker.
                    var lease = Guid.NewGuid();
                    var row = Guid.NewGuid();
                    string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"0:{confirmation.Content}")));
                    await source.Database.ExecuteSqlInterpolatedAsync($"""
                        INSERT INTO UnifiedSource.InboxMessages
                            (Id,MessageId,EventId,HandlerKey,Type,Content,ContractVersion,PayloadHash,SourceModule,
                             Status,LeaseId,LeaseUntilUtc,AttemptCount,CausationId)
                        VALUES ({row},{confirmation.MessageId},{confirmation.EventId},N'orderpro.inbox-persisted',
                            {confirmation.Contract},{confirmation.Content},1,{hash},{confirmation.SourceModule},1,
                            {lease},DATEADD(hour,1,SYSUTCDATETIME()),1,{original})
                        """, token);
                    await SendConfirmationAsync(endpoint, confirmation, token);
                    await WaitUntilUnifiedAsync(() => Task.FromResult(faults.Accepted.ContainsKey(confirmation)), token);
                    Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM UnifiedSource.InboxMessages
                        WHERE Id={row} AND Status=1 AND LeaseId={lease} AND AttemptCount=1
                        """).SingleAsync(token));
                    Assert.Equal(3, await source.Database.SqlQuery<int>($"""
                        SELECT CONVERT(int,Status) AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={original}
                        """).SingleAsync(token));
                    await source.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE UnifiedSource.InboxMessages SET LeaseUntilUtc=DATEADD(second,-1,SYSUTCDATETIME()) WHERE Id={row}
                        """, token);
                }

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
                else if (!existingLease)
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
                DateTime firstConfirmedAt = await source.Database.SqlQuery<DateTime>($"""
                    SELECT ConfirmedAtUtc AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={original}
                    """).SingleAsync(token);
                JsonObject modifiedContent = JsonNode.Parse(confirmation.Content)!.AsObject();
                modifiedContent["unexpected"] = true;
                ModuleMessageEnvelope conflictingPayload = confirmation with { Content = modifiedContent.ToJsonString() };
                await SendConfirmationAsync(endpoint, conflictingPayload, token);
                await WaitUntilUnifiedAsync(() => Task.FromResult(faults.Rejected.ContainsKey(conflictingPayload)), token);
                Assert.Equal(firstConfirmedAt, await source.Database.SqlQuery<DateTime>($"""
                    SELECT ConfirmedAtUtc AS [Value] FROM UnifiedSource.OutboxMessages WHERE Id={original}
                    """).SingleAsync(token));
                if (fast)
                {
                    Assert.Equal(existingLease ? 2 : 0, await source.Database.SqlQuery<int>($"""
                        SELECT AttemptCount AS [Value] FROM UnifiedSource.InboxMessages WHERE MessageId={confirmation.MessageId}
                        """).SingleAsync(token));
                }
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
        internal ConcurrentDictionary<ModuleMessageEnvelope, byte> Accepted { get; } = new();

        public Task PreConsume<T>(ConsumeContext<T> context) where T : class => Task.CompletedTask;
        public Task PostConsume<T>(ConsumeContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope message)
            {
                Accepted.TryAdd(message, 0);
            }

            return Task.CompletedTask;
        }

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
