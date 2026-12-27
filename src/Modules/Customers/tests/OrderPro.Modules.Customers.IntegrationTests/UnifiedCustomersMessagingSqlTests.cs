using MassTransit;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_customers_and_two_destinations_confirm_durable_reception_on_sql_and_rabbitmq()
    {
        string? endpoint = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), "Requires an isolated RabbitMQ vhost.");
        var rabbit = new Uri(endpoint);
        Assert.NotEmpty(rabbit.UserInfo);
        Assert.NotEqual("/", rabbit.AbsolutePath);
        string consumerInstance = $"unified-test-{Guid.NewGuid():N}";
        using var configuration = new ConfigurationManager { ["Customers:Messaging:Unified:Enabled"] = "true" };

        await WithDatabaseAsync(async (provider, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(85));
            CancellationToken token = timeout.Token;
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            IServiceProvider scoped = owner.ServiceProvider;
            await CreateUnifiedFixtureAsync<UnifiedSource>(scoped, token);
            await CreateUnifiedFixtureAsync<UnifiedNorth>(scoped, token);
            await CreateUnifiedFixtureAsync<UnifiedSouth>(scoped, token);
            if (ReadBenchmarkSetting("ORDERPRO_UNIFIED_BATCH", 0) > 0)
            {
                // Enable versioned reads only for the benchmark observer in this disposable database.
                await scoped.GetRequiredService<MessagingTestDb<UnifiedSource>>().Database
                    .ExecuteSqlRawAsync("ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON;", token);
            }

            IBusControl bus = provider.GetRequiredService<IBusControl>();
            IHostedService[] workers = [.. provider.GetServices<IHostedService>()
                .Where(service => service.GetType().Name.StartsWith("UnifiedMessagingWorker", StringComparison.Ordinal))];
            Assert.Equal(4, workers.Length);
            await bus.StartAsync(token);
            try
            {
                CustomersDbContext customers = scoped.GetRequiredService<CustomersDbContext>();
                var customerUser = Guid.NewGuid();
                var identityEvent = new CustomerMobileConfirmedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow,
                    customerUser, "Integration", "Customer", "09120000000", "0000006839");
                await bus.Publish(identityEvent, pipe => pipe.MessageId = identityEvent.Id, token);
                await WaitUntilUnifiedAsync(async () => await customers.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM customers.InboxMessages WHERE EventId = {identityEvent.Id} AND Status = 0
                    """).SingleAsync(token) == 1, token);
                Assert.Equal(1, await customers.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM customers.InboxMessages
                    WHERE MessageId = {identityEvent.Id} AND EventId = {identityEvent.Id}
                        AND Type = {MessageUrn.ForTypeString<CustomerMobileConfirmedIntegrationEvent>()}
                        AND ContractVersion = 1 AND SourceModule = N'identity' AND HandlerKey = N'customers.mobile-confirmed'
                    """).SingleAsync(token));
                Assert.False(await customers.Set<Customer>().AnyAsync(row => row.Id == customerUser, token));

                foreach (IHostedService worker in workers)
                {
                    await worker.StartAsync(ct);
                }

                await WaitForCustomerRegistrationAsync(customers, identityEvent.Id, token);
                Assert.True(await customers.Set<Customer>().AnyAsync(row => row.Id == customerUser, token));
                Assert.Equal(0, await customers.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.tables WHERE object_id = OBJECT_ID(N'customers.InboxState')").SingleAsync(token));

                MessagingTestDb<UnifiedSource> source = scoped.GetRequiredService<MessagingTestDb<UnifiedSource>>();
                MessagingTestDb<UnifiedNorth> north = scoped.GetRequiredService<MessagingTestDb<UnifiedNorth>>();
                MessagingTestDb<UnifiedSouth> south = scoped.GetRequiredService<MessagingTestDb<UnifiedSouth>>();
                var eventId = Guid.NewGuid();
                var rejected = Guid.NewGuid();
                var noConfirmation = Guid.NewGuid();
                await using (AsyncServiceScope publishing = provider.CreateAsyncScope())
                {
                    ITransactionalEventPublisher<UnifiedSource> publisher =
                        publishing.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<UnifiedSource>>();
                    var invalid = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
                    await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        publisher.PublishAsync(invalid, new EventDeliveryOptions { ContractVersion = 2 }, token));
                }

                await StageUnifiedProbeAsync(provider, new UnifiedProbe(eventId, DateTime.UtcNow, false),
                    ConfirmationMode.InboxPersisted, ["north", "south"], commit: true, token);
                await StageUnifiedProbeAsync(provider, new UnifiedProbe(rejected, DateTime.UtcNow, true),
                    ConfirmationMode.InboxPersisted, ["north"], commit: true, token);
                await StageUnifiedProbeAsync(provider, new UnifiedProbe(noConfirmation, DateTime.UtcNow, false),
                    ConfirmationMode.None, ["south"], commit: true, token);
                var rolledBack = Guid.NewGuid();
                await StageUnifiedProbeAsync(provider, new UnifiedProbe(rolledBack, DateTime.UtcNow, false),
                    ConfirmationMode.InboxPersisted, ["north"], commit: false, token);

                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE EventId = {eventId} AND Status = 4
                    """).SingleAsync(token) == 2, token);
                string[] confirmedTargets = [.. await source.Database.SqlQuery<string>($"""
                    SELECT TargetModule AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE EventId = {eventId} AND Status = 4 AND ContractVersion = 1
                        AND Type = {MessageUrn.ForTypeString<UnifiedProbe>()} AND SourceModule = N'source'
                    """).ToListAsync(token)];
                Assert.Equal(["north", "south"], confirmedTargets.Order(StringComparer.Ordinal));
                await VerifyConfirmationWhilePublishingAsync(provider, source, bus, token);
                Assert.Equal(2, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(DISTINCT Id) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId = {eventId}
                    """).SingleAsync(token));
                await WaitUntilUnifiedAsync(() => north.Set<UnifiedEffect>().AnyAsync(row => row.Id == eventId, token), token);
                await WaitUntilUnifiedAsync(() => south.Set<UnifiedEffect>().AnyAsync(row => row.Id == eventId, token), token);
                Assert.True(await north.Set<IdempotencyRecord>().AnyAsync(row => row.ResourceId == eventId, token));
                Assert.True(await south.Set<IdempotencyRecord>().AnyAsync(row => row.ResourceId == eventId, token));
                Assert.Equal(1, await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages
                    WHERE EventId = {eventId} AND Status = 3 AND ContractVersion = 1
                        AND Type = {MessageUrn.ForTypeString<UnifiedProbe>()} AND SourceModule = N'source' AND HandlerKey = N'probe.v1'
                    """).SingleAsync(token));
                Assert.Equal(1, await south.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSouth.InboxMessages
                    WHERE EventId = {eventId} AND Status = 3 AND ContractVersion = 1
                        AND Type = {MessageUrn.ForTypeString<UnifiedProbe>()} AND SourceModule = N'source' AND HandlerKey = N'probe.v1'
                    """).SingleAsync(token));
                await VerifyMissingConfirmationRecoveryAsync(source, north, eventId, token);

                await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.InboxMessages
                    WHERE EventId = {rejected} AND Status = 4 AND ProcessedOnUtc IS NULL
                    """).SingleAsync(token) == 1, token);
                Assert.False(await north.Set<UnifiedEffect>().AnyAsync(row => row.Id == rejected, token));
                Assert.False(await north.Set<IdempotencyRecord>().AnyAsync(row => row.ResourceId == rejected, token));
                Assert.Equal(0, await north.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventId = {rejected} AND EventKind = 1
                    """).SingleAsync(token));
                Assert.Equal(1, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId = {rejected} AND Status = 4
                    """).SingleAsync(token));

                await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                    WHERE EventId = {noConfirmation} AND Status = 2 AND ConfirmedAtUtc IS NULL
                    """).SingleAsync(token) == 1, token);
                Assert.Equal(0, await source.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages WHERE EventId = {rolledBack}
                    """).SingleAsync(token));

                var registered = new UserRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(),
                    "fixture@example.invalid", "Integration", "Registered");
                await bus.Publish(registered, pipe => pipe.MessageId = registered.Id, token);
                await WaitUntilUnifiedAsync(() => customers.Set<IdempotencyRecord>().AnyAsync(row => row.Id == registered.Id, token), token);
                await bus.Publish(registered, pipe => pipe.MessageId = Guid.NewGuid(), token);
                await WaitUntilUnifiedAsync(async () => await customers.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM customers.InboxMessages WHERE EventId = {registered.Id} AND Status = 3
                    """).SingleAsync(token) == 2, token);
                Assert.Equal(1, await customers.Set<IdempotencyRecord>().CountAsync(row => row.Id == registered.Id, token));
                Assert.Equal(0, await customers.Database.SqlQueryRaw<int>("""
                    SELECT COUNT(*) AS [Value] FROM sys.tables WHERE object_id = OBJECT_ID(N'customers.CustomerMutationReceipts')
                    """).SingleAsync(token));
                await MeasureUnifiedBatchAsync(provider, source, ct);
            }
            finally
            {
                foreach (IHostedService worker in workers)
                {
                    await worker.StopAsync(CancellationToken.None);
                }

                await bus.StopAsync(CancellationToken.None);
            }
        }, services =>
        {
            AddUnifiedFixture<UnifiedSource>(services, "source");
            AddUnifiedFixture<UnifiedNorth>(services, "north");
            AddUnifiedFixture<UnifiedSouth>(services, "south");
            services.AddMassTransit(configure =>
            {
                // A new SQL fixture must not drain Identity deliveries left in an earlier run's queue.
                CustomersModule.ConfigureConsumers(configuration)(configure, consumerInstance);
                configure.AddConfigureEndpointsCallback((name, endpoint) =>
                {
                    if (name.EndsWith(consumerInstance, StringComparison.Ordinal) && endpoint is IRabbitMqReceiveEndpointConfigurator rabbitEndpoint)
                    {
                        rabbitEndpoint.Durable = false;
                        rabbitEndpoint.AutoDelete = true;
                    }
                });
                configure.AddModuleEnvelopeConsumer<MessagingTestDb<UnifiedSource>, IUnifiedUnitOfWork<UnifiedSource>>("source", BenchmarkEnvelopeOptions());
                configure.AddModuleEnvelopeConsumer<MessagingTestDb<UnifiedNorth>, IUnifiedUnitOfWork<UnifiedNorth>>("north", BenchmarkEnvelopeOptions());
                configure.AddModuleEnvelopeConsumer<MessagingTestDb<UnifiedSouth>, IUnifiedUnitOfWork<UnifiedSouth>>("south", BenchmarkEnvelopeOptions());
                configure.UsingRabbitMq((context, bus) =>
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
        }, configureSettings: settings =>
        {
            settings["Customers:Messaging:Unified:Enabled"] = "true";
            settings["Customers:Messaging:Unified:Delivery:PollMilliseconds"] = "75";
        }, poolConnections: ReadBenchmarkSetting("ORDERPRO_UNIFIED_BATCH", 0) > 0);
    }

    private static async Task StageUnifiedProbeAsync(IServiceProvider provider, UnifiedProbe probe, ConfirmationMode mode,
        string[] targets, bool commit, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        ITransactionalEventPublisher<UnifiedSource> publisher = services.GetRequiredService<ITransactionalEventPublisher<UnifiedSource>>();
        MessagingTestDb<UnifiedSource> db = services.GetRequiredService<MessagingTestDb<UnifiedSource>>();
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(ct);
        await publisher.PublishAsync(probe, new EventDeliveryOptions { ConfirmationMode = mode, TargetModules = targets, ContractVersion = 1 }, ct);
        await services.GetRequiredService<IUnifiedUnitOfWork<UnifiedSource>>().SaveChangesAsync(ct);
        if (commit)
        {
            await transaction.CommitAsync(ct);
        }
    }

    private static async Task WaitForCustomerRegistrationAsync(CustomersDbContext customers, Guid eventId, CancellationToken ct)
    {
        RegistrationInboxState? observation = null;
        try
        {
            await WaitUntilUnifiedAsync(async () =>
            {
                observation = await customers.Database.SqlQuery<RegistrationInboxState>($"""
                    SELECT CONVERT(int, Status) AS Status, AttemptCount, Error
                    FROM customers.InboxMessages WHERE EventId = {eventId}
                    """).SingleAsync(ct);
                Assert.True(observation.Status != 4, $"Customer registration reached DeadLetter. {observation}");
                return observation.Status == 3;
            }, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested && !TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            Assert.Fail($"Customer registration did not complete before the fixture deadline. Last Inbox state: {observation}.");
        }
    }

    private sealed record RegistrationInboxState(int Status, int AttemptCount, string? Error);

    private static async Task WaitUntilUnifiedAsync(Func<Task<bool>> condition, CancellationToken ct)
    {
        while (!await condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(60), ct);
        }
    }

    private static async Task VerifyMissingConfirmationRecoveryAsync(MessagingTestDb<UnifiedSource> source,
        MessagingTestDb<UnifiedNorth> north, Guid eventId, CancellationToken ct)
    {
        await WaitUntilUnifiedAsync(async () => await north.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages
            WHERE EventId={eventId} AND EventKind=2 AND Status=2
            """).SingleAsync(ct) == 1, ct);
        Guid confirmationId = await north.Database.SqlQuery<Guid>($"""
            SELECT Id AS [Value] FROM UnifiedNorth.OutboxMessages WHERE EventId={eventId} AND EventKind=2
            """).SingleAsync(ct);

        // Model a confirmation that reached RabbitMQ but never became durable at the source.
        await using IDbContextTransaction transaction = await source.Database.BeginTransactionAsync(ct);
        await source.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM UnifiedSource.InboxMessages WHERE MessageId={confirmationId} AND Status=3;
            UPDATE UnifiedSource.OutboxMessages SET Status=3, ConfirmedAtUtc=NULL, NextAttemptAtUtc=SYSUTCDATETIME()
            WHERE EventId={eventId} AND TargetModule='north' AND Status=4;
            """, ct);
        await transaction.CommitAsync(ct);

        await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
            WHERE EventId={eventId} AND TargetModule='north' AND Status=4 AND ConfirmationAttemptCount=1
            """).SingleAsync(ct) == 1, ct);
        Assert.Equal(1, await north.Set<UnifiedEffect>().CountAsync(row => row.Id == eventId, ct));
        Assert.Equal(1, await north.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM UnifiedNorth.OutboxMessages WHERE Id={confirmationId} AND EventKind=2
            """).SingleAsync(ct));
    }

    private static async Task VerifyConfirmationWhilePublishingAsync(ServiceProvider provider,
        MessagingTestDb<UnifiedSource> source, IBus bus, CancellationToken ct)
    {
        var probe = new UnifiedProbe(Guid.NewGuid(), DateTime.UtcNow, false);
        var pause = new PauseUnifiedPublish(probe.Id, ct);
        ConnectHandle observer = bus.ConnectSendObserver(pause);
        try
        {
            await StageUnifiedProbeAsync(provider, probe, ConfirmationMode.InboxPersisted, ["north"], commit: true, ct);
            await pause.BrokerAccepted.Task.WaitAsync(ct);
            await WaitUntilUnifiedAsync(async () => await source.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value] FROM UnifiedSource.OutboxMessages
                WHERE EventId={probe.Id} AND Status=4 AND PublishedAtUtc IS NULL
                """).SingleAsync(ct) == 1, ct);
        }
        finally
        {
            pause.Release.TrySetResult();
            observer.Disconnect();
        }
    }

    private sealed class PauseUnifiedPublish(Guid eventId, CancellationToken ct, string module = "source") : ISendObserver
    {
        internal TaskCompletionSource BrokerAccepted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PreSend<T>(SendContext<T> context) where T : class => Task.CompletedTask;

        public async Task PostSend<T>(SendContext<T> context) where T : class
        {
            if (context.Message is ModuleMessageEnvelope envelope && envelope.SourceModule == module && envelope.EventId == eventId)
            {
                BrokerAccepted.TrySetResult();
                await Release.Task.WaitAsync(ct);
            }
        }

        public Task SendFault<T>(SendContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private static async Task CreateUnifiedFixtureAsync<TModule>(IServiceProvider provider, CancellationToken ct)
    {
        MessagingTestDb<TModule> db = provider.GetRequiredService<MessagingTestDb<TModule>>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(ct);
        string[] infrastructureTables = [.. db.Model.GetEntityTypes()
            .Where(entity => entity.ClrType != typeof(UnifiedEffect))
            .Select(entity => entity.GetTableName()!).Order(StringComparer.Ordinal)];
        Assert.Equal(["IdempotencyRecords", "InboxMessages", "OutboxMessages"], infrastructureTables);
    }

    private static void AddUnifiedFixture<TModule>(IServiceCollection services, string module, IInterceptor? interceptor = null,
        ModuleMessagingOptions? messagingOptions = null, bool registerVersionTwo = false)
    {
        services.AddDbContext<MessagingTestDb<TModule>>((provider, options) =>
        {
            options.UseSqlServer(provider.GetRequiredService<CustomersDbContext>().Database.GetConnectionString());
            if (interceptor is not null)
            {
                options.AddInterceptors(interceptor);
            }
        });
        services.AddModuleCommandPersistence<MessagingTestDb<TModule>, IUnifiedUnitOfWork<TModule>, UnifiedUnitOfWork<TModule>>();
        services.AddScoped<UnifiedProbeHandler<TModule>>();
        var routes = new ModuleMessagingRoutes(module);
        if (module == "source")
        {
            routes.AddOutgoing<UnifiedProbe>();
            if (registerVersionTwo)
            {
                routes.AddOutgoing<UnifiedProbe>(2);
            }
        }
        else
        {
            routes.AddInboxHandler<UnifiedProbe, UnifiedProbeHandler<TModule>>("source", "probe.v1");
            routes.AddOutgoing<UnifiedEffectEvent>();
            if (registerVersionTwo)
            {
                services.AddScoped<VersionTwoProbeHandler<TModule>>();
                routes.AddInboxHandler<UnifiedProbe, VersionTwoProbeHandler<TModule>>("source", "probe.v1", 2);
            }
        }

        services.AddModuleMessaging<TModule, MessagingTestDb<TModule>, IUnifiedUnitOfWork<TModule>>(routes,
            messagingOptions ?? new ModuleMessagingOptions
            {
                OutboxWorkerCount = module == "source" ? ReadBenchmarkSetting("ORDERPRO_UNIFIED_WORKERS", 1) : ReadBenchmarkSetting("ORDERPRO_UNIFIED_DEST_WORKERS", 1),
                InboxWorkerCount = module == "source" ? ReadBenchmarkSetting("ORDERPRO_UNIFIED_SOURCE_INBOX", 1)
                    : ReadBenchmarkSetting("ORDERPRO_UNIFIED_DEST_INBOX", 1),
                ConfirmationTimeoutSeconds = ReadBenchmarkSetting("ORDERPRO_UNIFIED_BATCH", 0) == 0 ? 3 : 180,
                ClaimBatchSize = module == "source"
                    ? ReadBenchmarkSetting("ORDERPRO_UNIFIED_CLAIM_SIZE", 1)
                    : ReadBenchmarkSetting("ORDERPRO_UNIFIED_DEST_INBOX_CLAIM_SIZE", ReadBenchmarkSetting("ORDERPRO_UNIFIED_CLAIM_SIZE", 1)),
                ConfirmationReceiptBatchSize = module == "source" ? 1 : ReadBenchmarkSetting("ORDERPRO_UNIFIED_RECEIPT_BATCH_SIZE", 1),
                ProcessConfirmationsOnReceive = module == "source" && ReadBenchmarkSetting("ORDERPRO_UNIFIED_FAST_CONFIRMATION", 0) == 1,
                ConfirmationInFlightLimit = module == "source" ? ReadBenchmarkSetting("ORDERPRO_CONFIRM_WINDOW", 0) : 0,
                ConfirmationInboxPriorityBurst = module == "source" ? ReadBenchmarkSetting("ORDERPRO_CONFIRM_PRIORITY", 0) : 0,
                ConfirmationOutboxPriorityBurst = module == "source" ? 0 : ReadBenchmarkSetting("ORDERPRO_CONFIRM_PRIORITY", 0),
                Delivery = new ModuleOutboxOptions
                {
                    PollMilliseconds = 75, BatchSize = 4, MaxAttempts = 2, LeaseSeconds = 8, PublishTimeoutSeconds = 2,
                    InitialRetryMilliseconds = 75, MaxRetryMilliseconds = 200
                }
            }, typeof(TModule).Assembly);
    }

    private static int ReadBenchmarkSetting(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), CultureInfo.InvariantCulture, out int value) ? value : fallback;

    internal sealed class UnifiedSource;
    internal sealed class UnifiedNorth;
    internal sealed class UnifiedSouth;
    internal sealed record UnifiedProbe(Guid Id, DateTime OccurredOnUtc, bool Reject) : IIntegrationEvent;
    internal sealed record UnifiedEffectEvent(Guid Id, DateTime OccurredOnUtc) : IIntegrationEvent;
    internal sealed record UnifiedEffect(Guid Id);

    internal sealed class UnifiedProbeHandler<TModule>(
        MessagingTestDb<TModule> db, IUnifiedUnitOfWork<TModule> unitOfWork, ITransactionExecutor<IUnifiedUnitOfWork<TModule>> executor,
        ModuleIdempotencyStore<MessagingTestDb<TModule>> store, ITransactionalEventPublisher<TModule> publisher)
        : IntegrationEventHandler<UnifiedProbe>
    {
        public override Task Handle(UnifiedProbe integrationEvent, CancellationToken cancellationToken = default) =>
            executor.ExecuteAsync(unitOfWork, async token =>
            {
                ModuleIdempotencyStore<MessagingTestDb<TModule>>.Reservation reservation = await store.ReserveAsync(
                    new IdempotencyIdentity("probe", "test", integrationEvent.Id.ToString("D")), "fixture-fingerprint", token);
                if (!reservation.IsNew)
                {
                    return reservation.State == ModuleIdempotencyStore<MessagingTestDb<TModule>>.ReservationState.Completed
                        ? Result.Success()
                        : Result.Failure(Error.Conflict("Probe.Conflict", "Duplicate conflict or incomplete reservation"));
                }

                db.Set<UnifiedEffect>().Add(new UnifiedEffect(integrationEvent.Id));
                store.Complete(reservation, integrationEvent.Id, DateTime.UtcNow);
                await publisher.PublishAsync(new UnifiedEffectEvent(integrationEvent.Id, DateTime.UtcNow), token);
                return integrationEvent.Reject ? Result.Failure(Error.Conflict("Probe.Rejected", "Fixture rejection")) : Result.Success();
            }, TransactionIsolation.Serializable, cancellationToken);
    }

#pragma warning disable S2326 // Each synthetic DbContext owns a distinct unit of work.
    internal interface IUnifiedUnitOfWork<TModule> : ICommandUnitOfWork;
#pragma warning restore S2326

    internal sealed class UnifiedUnitOfWork<TModule>(MessagingTestDb<TModule> db)
        : EfUnitOfWork<MessagingTestDb<TModule>>(db), IUnifiedUnitOfWork<TModule>;

    internal sealed class MessagingTestDb<TModule>(DbContextOptions<MessagingTestDb<TModule>> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            string schema = typeof(TModule).Name;
            modelBuilder.HasDefaultSchema(schema);
            modelBuilder.ConfigureModuleMessaging(schema, useCoveringInboxClaimIndex: true,
                useNonConfirmPendingClaimIndex: typeof(TModule) == typeof(UnifiedSource),
                useEventKindActiveClaimIndex: typeof(TModule) != typeof(UnifiedSource)
                    && ReadBenchmarkSetting("ORDERPRO_UNIFIED_KIND_INDEX", 0) == 1);
            modelBuilder.Entity<UnifiedEffect>().HasKey(row => row.Id);
        }
    }
}
