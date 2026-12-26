using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using System.Diagnostics.Metrics;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Unified_distinguishes_an_unfinished_reservation_from_replay_and_clears_a_rollback(bool leaveIncomplete) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope first = provider.CreateAsyncScope();
            CustomersDbContext db = first.ServiceProvider.GetRequiredService<CustomersDbContext>();
            ModuleIdempotencyStore<CustomersDbContext> store = first.ServiceProvider.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
            var identity = new IdempotencyIdentity("fixture", "pending", Guid.NewGuid().ToString("N"));

            Guid originalId;
            await using (IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(ct))
            {
                ModuleIdempotencyStore<CustomersDbContext>.Reservation firstReservation = await store.ReserveAsync(identity, "first", ct);
                originalId = firstReservation.Record.Id;
                Assert.True(firstReservation.IsNew);
                ModuleIdempotencyStore<CustomersDbContext>.Reservation repeated = await store.ReserveAsync(identity, "first", ct);
                Assert.Equal(ModuleIdempotencyStore<CustomersDbContext>.ReservationState.Incomplete, repeated.State);
                Assert.Equal(originalId, repeated.Record.Id);
                Assert.Equal(ModuleIdempotencyStore<CustomersDbContext>.ReservationState.Conflict,
                    (await store.ReserveAsync(identity, "different", ct)).State);

                if (leaveIncomplete)
                {
                    await transaction.CommitAsync(ct);
                }
                else
                {
                    store.Complete(firstReservation, Guid.NewGuid(), DateTime.UtcNow);
                    Assert.Equal(ModuleIdempotencyStore<CustomersDbContext>.ReservationState.Incomplete,
                        (await store.ReserveAsync(identity, "first", ct)).State);
                    using var cancellation = new CancellationTokenSource();
                    await cancellation.CancelAsync();
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new CustomersUnitOfWork(db).SaveChangesAsync(cancellation.Token));
                    await transaction.RollbackAsync(ct);
                }
            }

            await using AsyncServiceScope second = provider.CreateAsyncScope();
            CustomersDbContext other = second.ServiceProvider.GetRequiredService<CustomersDbContext>();
            ModuleIdempotencyStore<CustomersDbContext> secondStore = second.ServiceProvider.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
            await using IDbContextTransaction independent = await other.Database.BeginTransactionAsync(ct);
            ModuleIdempotencyStore<CustomersDbContext>.Reservation result = await secondStore.ReserveAsync(identity, "first", ct);
            Assert.Equal(leaveIncomplete ? ModuleIdempotencyStore<CustomersDbContext>.ReservationState.Incomplete
                : ModuleIdempotencyStore<CustomersDbContext>.ReservationState.New, result.State);
            Assert.Null(result.Record.CompletedAtUtc);
            Assert.Equal(leaveIncomplete, originalId == result.Record.Id);
            await independent.RollbackAsync(ct);
        });

    [Fact]
    public Task Customers_receipt_id_cannot_read_another_idempotency_operation() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            CustomersDbContext db = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
            ModuleIdempotencyStore<CustomersDbContext> store = owner.ServiceProvider.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
            IBusinessIdempotencyStore<CustomersWriteModule> idempotency = owner.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
            var unrelated = Guid.NewGuid();
            var wrongScope = Guid.NewGuid();
            store.StageCompleted(unrelated, new IdempotencyIdentity("messaging-recovery", "operator", "fixture"), "fixture",
                Guid.NewGuid(), DateTime.UtcNow);
            store.StageCompleted(wrongScope, new IdempotencyIdentity("customers-mutation", "operator", "fixture"), "fixture",
                Guid.NewGuid(), DateTime.UtcNow);
            await new CustomersUnitOfWork(db).SaveChangesAsync(ct);
            var operation = new BusinessIdempotencyRequest(new IdempotencyIdentity("customers.fixture", "module", "fixture"),
                "new-fingerprint", new IdempotencyIdentity("customers-mutation", "module", "fixture"), ["fixture"]);
            Assert.Equal(BusinessIdempotencyStatus.Available, (await idempotency.InspectAsync(operation with { RecordId = unrelated }, ct)).Status);
            Assert.Equal(BusinessIdempotencyStatus.Available, (await idempotency.InspectAsync(operation with { RecordId = wrongScope }, ct)).Status);
        }, configureSettings: settings =>
        {
            settings["Customers:Messaging:Unified:Enabled"] = "true";
            settings["Customers:Messaging:Unified:ReadLegacyReceipts"] = "false";
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unified_confirmation_requires_a_new_authorized_operation_after_a_terminal_resend(bool exhaustedResends)
    {
        Uri rabbit = GetOutageRabbit();
        var deadLetterMetric = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using MeterListener telemetry = ObserveConfirmationDeadLetters(deadLetterMetric);
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(55));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            var options = new ModuleMessagingOptions
            {
                ConfirmationTimeoutSeconds = 180, ConfirmationRetryLimit = 1,
                Delivery = new ModuleOutboxOptions { PollMilliseconds = 75, LeaseSeconds = 15, PublishTimeoutSeconds = 4 }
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
            var capture = new CaptureOriginalDelivery(probe.Id);
            ConnectHandle observed = sourceBus.ConnectSendObserver(capture);
            await sourceBus.StartAsync(token);
            await northBus.StartAsync(token);
            try
            {
                await StageUnifiedProbeAsync(sourceProvider, probe, ConfirmationMode.InboxPersisted, ["north"], true, token);
                await sourceWorker.StartAsync(token);
                ModuleMessageEnvelope original = await capture.Message.Task.WaitAsync(token);
                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventId={probe.Id} AND EventKind=2
                    """).SingleAsync(token) == 1, token);
                Guid confirmation = await north.Database.SqlQuery<Guid>($"""
                    SELECT Id AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventId={probe.Id} AND EventKind=2
                    """).SingleAsync(token);
                await north.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedNorth.OutboxMessages SET Status={(exhaustedResends ? 2 : 6)}, ConfirmationAttemptCount=1,
                        ProcessedOnUtc=SYSUTCDATETIME(), DeadLetteredAtUtc=CASE WHEN {(exhaustedResends ? 1 : 0)}=0 THEN SYSUTCDATETIME() END
                    WHERE Id={confirmation}
                    """, token);
                ISendEndpoint originalEndpoint = await sourceBus.GetSendEndpoint(new Uri("queue:orderpro-module-north"));
                await SendConfirmationAsync(originalEndpoint, original, token);
                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages
                    WHERE Id={confirmation} AND Status=6 AND ConfirmationAttemptCount=1
                    """).SingleAsync(token) == 1, token);

                if (exhaustedResends)
                {
                    await deadLetterMetric.Task.WaitAsync(token);
                }
                else
                {
                    await northWorker.StartAsync(token);
                    await VerifyDeadLetterRetainsInboxAsync(north, connection, rabbit, options, original.MessageId, token);
                }

                UnifiedMessagingRecovery<MessagingTestDb<UnifiedNorth>> recovery =
                    northScope.ServiceProvider.GetRequiredService<UnifiedMessagingRecovery<MessagingTestDb<UnifiedNorth>>>();
                var operation = Guid.NewGuid();
                Assert.True(await recovery.RequeueDeadLetterAsync(confirmation, operation, outbox: true, token));
                Assert.False(await recovery.RequeueDeadLetterAsync(confirmation, operation, outbox: true, token));
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    recovery.RequeueDeadLetterAsync(Guid.NewGuid(), operation, outbox: true, token));

                // A repeated operation must remain inert even if the same delivery later dead-letters again.
                await north.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE UnifiedNorth.OutboxMessages SET Status=6, DeadLetteredAtUtc=SYSUTCDATETIME() WHERE Id={confirmation}
                    """, token);
                Assert.False(await recovery.RequeueDeadLetterAsync(confirmation, operation, outbox: true, token));
                Assert.True(await recovery.RequeueDeadLetterAsync(confirmation, Guid.NewGuid(), outbox: true, token));
                if (exhaustedResends)
                {
                    await northWorker.StartAsync(token);
                }

                await WaitForRecoveredProbeAsync(source, north, probe.Id, original.MessageId, token);
                Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages
                    WHERE EventId={probe.Id} AND EventKind=2 AND Id={confirmation}
                    """).SingleAsync(token));
            }
            finally
            {
                observed.Disconnect();
                await northWorker.StopAsync(CancellationToken.None);
                await sourceWorker.StopAsync(CancellationToken.None);
                await northBus.StopAsync(CancellationToken.None);
                await sourceBus.StopAsync(CancellationToken.None);
            }
        });
    }

    private static MeterListener ObserveConfirmationDeadLetters(TaskCompletionSource observed)
    {
        var listener = new MeterListener
        {
            InstrumentPublished = static (instrument, target) =>
            {
                if (instrument.Meter.Name == "OrderPro.ModuleMessaging" && instrument.Name == "orderpro.messaging.dead_letters")
                {
                    target.EnableMeasurementEvents(instrument);
                }
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            foreach (KeyValuePair<string, object?> tag in tags)
            {
                if (value > 0 && tag.Key == "kind" && Equals(tag.Value, "confirmation"))
                {
                    observed.TrySetResult();
                }
            }
        });
        listener.Start();
        return listener;
    }

    private static async Task VerifyDeadLetterRetainsInboxAsync(MessagingTestDb<UnifiedNorth> north, string connection,
        Uri rabbit, ModuleMessagingOptions options, Guid messageId, CancellationToken ct)
    {
        await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE MessageId={messageId} AND Status=3
            """).SingleAsync(ct) == 1, ct);
        var expiredReceipt = Guid.NewGuid();
        await north.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE UnifiedNorth.InboxMessages SET ProcessedOnUtc=DATEADD(day,-30,SYSUTCDATETIME())
            WHERE MessageId={messageId};
            INSERT INTO UnifiedNorth.IdempotencyRecords
                (Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResultVersion,CompletedAtUtc,ExpiresAtUtc)
            VALUES ({expiredReceipt},N'fixture',N'retention',N'cleanup-marker',N'fixture',1,SYSUTCDATETIME(),
                DATEADD(day,-1,SYSUTCDATETIME()));
            """, ct);
        await using ServiceProvider maintenance = CreateOutageProvider<UnifiedNorth>(connection, rabbit, "north", options: options, receive: false);
        IHostedService maintenanceWorker = GetOutageWorker(maintenance);
        await maintenanceWorker.StartAsync(ct);
        try
        {
            await WaitUntilUnifiedAsync(async () => !await north.Set<IdempotencyRecord>().AnyAsync(row => row.Id == expiredReceipt, ct), ct);
            Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages WHERE MessageId={messageId} AND Status=3
                """).SingleAsync(ct));
        }
        finally
        {
            await maintenanceWorker.StopAsync(CancellationToken.None);
        }
    }

    private sealed class CaptureOriginalDelivery(Guid eventId) : ISendObserver
    {
        internal TaskCompletionSource<ModuleMessageEnvelope> Message { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task PreSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;

        public Task PostSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope { SourceModule: "source" } envelope && envelope.EventId == eventId)
            {
                Message.TrySetResult(envelope);
            }

            return Task.CompletedTask;
        }

        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }
}
