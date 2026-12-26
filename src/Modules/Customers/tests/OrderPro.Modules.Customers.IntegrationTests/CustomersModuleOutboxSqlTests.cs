using System.Data;
using System.Net;
using System.Net.Sockets;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Shared_module_outbox_recovers_in_sql_and_rabbitmq_with_isolated_publishers()
    {
        string? endpoint = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), "Requires a disposable RabbitMQ vhost.");
        var rabbit = new Uri(endpoint);
        Assert.NotEmpty(rabbit.UserInfo);
        Assert.NotEqual("/", rabbit.AbsolutePath);

        await WithDatabaseAsync(async (provider, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(110));
            CancellationToken token = timeout.Token;
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            CustomersDbContext admin = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
            await admin.Database.EnsureDeletedAsync(token);
            await admin.GetService<IMigrator>().MigrateAsync("20261222115500_CoverUnifiedInboxClaim", token);
            string connection = admin.Database.GetConnectionString()!;
            const string queue = "customers-shared-outbox-test";
            IBusControl receiver = CreateProbeBus(rabbit, (ushort)rabbit.Port, queue, connection);
            await receiver.StartAsync(token);
            await using var proxy = new OutboxBrokerRelay(rabbit.Port);
            proxy.Start();
            try
            {
                var rollback = Guid.NewGuid();
                var pending = Guid.NewGuid();
                var exhausted = Guid.NewGuid();
                var other = Guid.NewGuid();
                var correlation = Guid.NewGuid();
                var conversation = Guid.NewGuid();
                var request = Guid.NewGuid();
                var crash = Guid.NewGuid();
                var metadata = new ModuleOutboxMetadata(correlation, conversation, request, new Uri($"queue:{queue}"),
                    "store-registered", new Dictionary<string, string>(StringComparer.Ordinal) { ["test-header"] = "فارسی" });

                IBusControl initial = CreateProbeBus(rabbit, proxy.Port);
                await initial.StartAsync(token);
                try
                {
                    await using ServiceProvider publisher = CreateOutboxServices(connection, initial);
                    await using (AsyncServiceScope scope = publisher.CreateAsyncScope())
                    {
                        OtherOutboxTestDb otherDb = scope.ServiceProvider.GetRequiredService<OtherOutboxTestDb>();
                        await otherDb.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(token);
                    }

                    await StageCustomerAsync(publisher, rollback, false, null, token, async () =>
                    {
                        await using AsyncServiceScope scope = publisher.CreateAsyncScope();
                        IServiceProvider scoped = scope.ServiceProvider;
                        ITransactionalEventPublisher<OtherOutboxTestModule> otherPublisher = scoped.GetRequiredService<ITransactionalEventPublisher<OtherOutboxTestModule>>();
                        Assert.Same(otherPublisher, scoped.GetRequiredService<ITransactionalEventPublisher<OtherOutboxTestModule>>());
                        Assert.NotSame(otherPublisher, scoped.GetRequiredService<ITransactionalEventPublisher<CustomersWriteModule>>());
                        await otherPublisher.PublishAsync(new SharedOutboxProbe(other, DateTime.UtcNow, "other"), token);
                        OtherOutboxTestDb otherDb = scoped.GetRequiredService<OtherOutboxTestDb>();
                        await otherDb.SaveChangesAsync(token);
                        await scoped.GetRequiredService<ModuleOutboxDispatcher<OtherOutboxTestDb>>().DispatchBatchAsync(token);
                    });
                    Assert.False(await CustomerPersistedAsync(admin, rollback, token));
                    Assert.False((await ReadOutboxAsync(admin, rollback, token)).Exists);

                    await StageCustomerAsync(publisher, pending, true, metadata, token);
                    Assert.True(await CustomerPersistedAsync(admin, pending, token));
                    Assert.True((await ReadOutboxAsync(admin, pending, token)).Exists);

                    ProbeDelivery otherDelivery = await WaitForProbeAsync(connection, other, 1, token);
                    Assert.Equal("other", otherDelivery.Stream);
                    Assert.False((await ReadOutboxAsync(admin, other, token)).Exists);
                    await proxy.BlockAsync();
                    await DispatchCustomersAsync(publisher, token);
                    Assert.Equal(1, (await ReadOutboxAsync(admin, pending, token)).Attempts);
                    Assert.Null((await ReadOutboxAsync(admin, pending, token)).DeliveredAt);
                    // Delay one message in SQL to leave it pending across the sender restart.
                    await admin.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE customers.ModuleOutboxMessages SET AvailableAt = DATEADD(second, 30, SYSUTCDATETIME())
                        WHERE Id = {pending}
                        """, token);
                    await StageCustomerAsync(publisher, exhausted, true, null, token);
                    await DispatchCustomersAsync(publisher, token);
                    await Task.Delay(TimeSpan.FromMilliseconds(100), token);
                    await DispatchCustomersAsync(publisher, token);
                    Assert.NotNull((await ReadOutboxAsync(admin, exhausted, token)).FailedAt);
                    Assert.False(await HasProbeAsync(connection, exhausted, token));
                }
                finally
                {
                    await initial.StopAsync(CancellationToken.None);
                }

                proxy.Start();
                IBusControl restarted = CreateProbeBus(rabbit, proxy.Port);
                IBusControl competing = CreateProbeBus(rabbit, proxy.Port);
                await Task.WhenAll(restarted.StartAsync(token), competing.StartAsync(token));
                try
                {
                    await using ServiceProvider first = CreateOutboxServices(connection, restarted);
                    await using ServiceProvider second = CreateOutboxServices(connection, competing);
                    await StageCustomerAsync(first, crash, true, null, token);
                    // The claim succeeds. The final UPDATE fails after the broker accepts the message.
                    await admin.Database.ExecuteSqlRawAsync("""
                        ALTER TABLE customers.ModuleOutboxMessages
                        ADD CONSTRAINT CK_test_failed_ack CHECK (DeliveredAt IS NULL)
                        """, token);
                    try
                    {
                        SqlException error = await Assert.ThrowsAsync<SqlException>(() => DispatchCustomersAsync(first, token));
                        Assert.Equal(547, error.Number);
                        await WaitForProbeAsync(connection, crash, 1, token);
                        Assert.Null((await ReadOutboxAsync(admin, crash, token)).DeliveredAt);
                    }
                    finally
                    {
                        await admin.Database.ExecuteSqlRawAsync("""
                            ALTER TABLE customers.ModuleOutboxMessages DROP CONSTRAINT CK_test_failed_ack
                            """, CancellationToken.None);
                    }

                    Guid[] concurrent = [.. Enumerable.Range(0, 7).Select(_ => Guid.NewGuid())];
                    foreach (Guid messageId in concurrent)
                    {
                        await StageCustomerAsync(first, messageId, true, null, token);
                    }

                    await admin.Database.ExecuteSqlInterpolatedAsync($"""
                        UPDATE customers.ModuleOutboxMessages SET AvailableAt = SYSUTCDATETIME()
                        WHERE Id = {pending}
                        """, token);
                    Assert.All(await Task.WhenAll(DispatchCustomersAsync(first, token), DispatchCustomersAsync(second, token)),
                        count => Assert.True(count > 0));
                    await DispatchCustomersAsync(first, token);
                    foreach (Guid messageId in concurrent)
                    {
                        ProbeDelivery delivery = await WaitForProbeAsync(connection, messageId, 1, token);
                        Assert.Equal(messageId, delivery.Id);
                        Assert.Equal(1, (await ReadOutboxAsync(admin, messageId, token)).Attempts);
                    }

                    ProbeDelivery routed = await WaitForProbeAsync(connection, pending, 1, token);
                    Assert.Equal(pending, routed.LogicalId);
                    Assert.Equal(correlation, routed.CorrelationId);
                    Assert.Equal(conversation, routed.ConversationId);
                    Assert.Equal(request, routed.RequestId);
                    Assert.Equal("فارسی", routed.Header);
                    Assert.Equal("store-registered", routed.RoutingKey);

                    await using (AsyncServiceScope scope = first.CreateAsyncScope())
                    {
                        ModuleOutboxDispatcher<HistoricalCustomersOutboxDb> dispatcher = scope.ServiceProvider.GetRequiredService<ModuleOutboxDispatcher<HistoricalCustomersOutboxDb>>();
                        Assert.True(await dispatcher.RequeueFailedAsync(exhausted, token));
                        Assert.False(await dispatcher.RequeueFailedAsync(exhausted, token));
                    }

                    IHostedService worker = first.GetServices<IHostedService>().First();
                    await worker.StartAsync(token);
                    try
                    {
                        Assert.Equal(exhausted, (await WaitForProbeAsync(connection, exhausted, 1, token)).LogicalId);
                        ProbeDelivery redelivered = await WaitForProbeAsync(connection, crash, 2, token);
                        Assert.Equal(crash, redelivered.LogicalId);
                        while ((await ReadOutboxAsync(admin, crash, token)).DeliveredAt is null)
                        {
                            await Task.Delay(TimeSpan.FromMilliseconds(60), token);
                        }
                        Assert.Equal(2, (await ReadOutboxAsync(admin, crash, token)).Attempts);
                    }
                    finally
                    {
                        await worker.StopAsync(CancellationToken.None);
                    }

                    Assert.False(await HasProbeAsync(connection, rollback, token));
                    await ExerciseOutboxPoisonMessagesAsync(first, admin, pending, token);
                    await ExerciseStaleOutboxWorkerAsync(first, second, admin, token);
                    await RunOutboxBenchmarkAsync(first, second, ct);
                }
                finally
                {
                    await Task.WhenAll(restarted.StopAsync(CancellationToken.None), competing.StopAsync(CancellationToken.None));
                }
            }
            finally
            {
                await receiver.StopAsync(CancellationToken.None);
            }
        });
    }

    private static ServiceProvider CreateOutboxServices(string connection, IBus bus)
    {
        // Exercise the shared legacy dispatcher against the historical Customers tables.
        // Production module registration only supports Unified messaging.
        IServiceCollection services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDateTimeProvider, TestClock>()
            .AddSingleton(bus)
            .AddDbContext<HistoricalCustomersOutboxDb>(options => options.UseSqlServer(connection))
            .AddScoped<HistoricalCustomersOutboxUnitOfWork>();
        services.AddDbContext<OtherOutboxTestDb>(options => options.UseSqlServer(connection));
        var settings = new ModuleOutboxOptions
        {
            Enabled = true, BatchSize = 3, MaxAttempts = 2, PollMilliseconds = 60,
            PublishTimeoutSeconds = 1, LeaseSeconds = 5, InitialRetryMilliseconds = 50, MaxRetryMilliseconds = 50
        };
        services.AddModuleTransactionalOutbox<CustomersWriteModule, HistoricalCustomersOutboxDb>(settings, typeof(SharedOutboxProbe));
        services.AddModuleTransactionalOutbox<OtherOutboxTestModule, OtherOutboxTestDb>(settings, typeof(SharedOutboxProbe));
        Assert.Throws<InvalidOperationException>(() =>
            services.AddModuleTransactionalOutbox<CustomersWriteModule, HistoricalCustomersOutboxDb>(settings, typeof(SharedOutboxProbe)));
        return services.BuildServiceProvider();
    }

    private static async Task StageCustomerAsync(IServiceProvider provider, Guid id, bool commit,
        ModuleOutboxMetadata? metadata, CancellationToken ct, Func<Task>? beforeRollback = null)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IServiceProvider scoped = scope.ServiceProvider;
        HistoricalCustomersOutboxDb db = scoped.GetRequiredService<HistoricalCustomersOutboxDb>();
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        db.Set<Customer>().Add(
            Customer.Create(id, "Shared", id.ToString("N"), "Test", "Customer", "", "", "", "", "", "", 0,
                "", "", null, DateTime.UtcNow).Value);
        ModuleOutboxPublisher<CustomersWriteModule, HistoricalCustomersOutboxDb> publisher = scoped.GetRequiredService<ModuleOutboxPublisher<CustomersWriteModule, HistoricalCustomersOutboxDb>>();
        await publisher.PublishAsync(new SharedOutboxProbe(id, DateTime.UtcNow, "customers"), metadata ?? new(), ct);
        Assert.False(await db.Database.SqlQuery<int>($"""
            SELECT 1 AS [Value] FROM customers.ModuleOutboxMessages WHERE Id = {id}
            """).AnyAsync(ct));
        await scoped.GetRequiredService<HistoricalCustomersOutboxUnitOfWork>().SaveChangesAsync(ct);
        if (commit)
        {
            await transaction.CommitAsync(ct);
        }
        else
        {
            if (beforeRollback is not null)
            {
                await beforeRollback();
            }

            await transaction.RollbackAsync(ct);
        }
    }

    private static Task<bool> CustomerPersistedAsync(CustomersDbContext db, Guid id, CancellationToken ct) =>
        db.Set<Customer>().AnyAsync(customer => customer.Id == id, ct);

    private static async Task<OutboxState> ReadOutboxAsync(CustomersDbContext db, Guid id, CancellationToken ct) =>
        await db.Database.SqlQuery<OutboxState>($"""
            SELECT CONVERT(bit, 1) AS [Exists], Attempts, DeliveredAt, FailedAt
            FROM customers.ModuleOutboxMessages WHERE Id = {id}
            """).SingleOrDefaultAsync(ct) ?? new();

    private static async Task<int> DispatchCustomersAsync(IServiceProvider provider, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ModuleOutboxDispatcher<HistoricalCustomersOutboxDb>>().DispatchBatchAsync(ct);
    }

    private static async Task ExerciseOutboxPoisonMessagesAsync(ServiceProvider provider, CustomersDbContext admin, Guid delivered,
        CancellationToken ct)
    {
        var unknown = Guid.NewGuid();
        var malformed = Guid.NewGuid();
        var loweredLimit = Guid.NewGuid();
        await StageCustomerAsync(provider, unknown, true, null, ct);
        await StageCustomerAsync(provider, malformed, true, null, ct);
        await StageCustomerAsync(provider, loweredLimit, true, null, ct);
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            IServiceProvider scoped = scope.ServiceProvider;
            ITransactionalEventPublisher<CustomersWriteModule> publisher =
                scoped.GetRequiredService<ITransactionalEventPublisher<CustomersWriteModule>>();
            await publisher.PublishAsync(new SharedOutboxProbe(unknown, DateTime.UtcNow, "conflicting"), ct);
            await Assert.ThrowsAsync<CommandWriteException>(() =>
                scoped.GetRequiredService<HistoricalCustomersOutboxUnitOfWork>().SaveChangesAsync(ct));
        }

        string body = await admin.Database.SqlQuery<string>($"""
            SELECT Body AS [Value] FROM customers.ModuleOutboxMessages WHERE Id = {unknown}
            """).SingleAsync(ct);
        Assert.Contains("customers", body, StringComparison.Ordinal);
        Assert.DoesNotContain("conflicting", body, StringComparison.Ordinal);
        await admin.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE customers.ModuleOutboxMessages SET Contract = 'unknown:test' WHERE Id = {unknown};
            UPDATE customers.ModuleOutboxMessages SET Body = N'!invalid json' WHERE Id = {malformed};
            UPDATE customers.ModuleOutboxMessages SET Attempts = 10 WHERE Id = {loweredLimit};
            UPDATE customers.ModuleOutboxMessages SET DeliveredAt = DATEADD(day, -8, SYSUTCDATETIME()) WHERE Id = {delivered};
            """, ct);

        Assert.Equal(2, await DispatchCustomersAsync(provider, ct));
        Assert.Equal(1, (await ReadOutboxAsync(admin, unknown, ct)).Attempts);
        Assert.NotNull((await ReadOutboxAsync(admin, unknown, ct)).FailedAt);
        Assert.NotNull((await ReadOutboxAsync(admin, malformed, ct)).FailedAt);

        // The row with ten attempts represents a record written before the configured limit was lowered.
        await using ServiceProvider restarted = CreateOutboxServices(admin.Database.GetConnectionString()!, provider.GetRequiredService<IBus>());
        IHostedService maintenance = restarted.GetServices<IHostedService>().First();
        await maintenance.StartAsync(ct);
        try
        {
            while ((await ReadOutboxAsync(admin, loweredLimit, ct)).FailedAt is null)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(60), ct);
            }

            Assert.False((await ReadOutboxAsync(admin, delivered, ct)).Exists);
            Assert.True((await ReadOutboxAsync(admin, unknown, ct)).Exists);
        }
        finally
        {
            await maintenance.StopAsync(CancellationToken.None);
        }
    }

    private static async Task ExerciseStaleOutboxWorkerAsync(ServiceProvider first, ServiceProvider second,
        CustomersDbContext admin, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        await StageCustomerAsync(first, id, true, null, ct);
        var oldOwner = new PausedOutboxPublish(id);
        var newOwner = new PausedOutboxPublish(id);
        ConnectHandle oldObserver = first.GetRequiredService<IBus>().ConnectPublishObserver(oldOwner);
        ConnectHandle newObserver = second.GetRequiredService<IBus>().ConnectPublishObserver(newOwner);
        try
        {
            Task<int> oldDispatch = DispatchCustomersAsync(first, ct);
            await oldOwner.Accepted.Task.WaitAsync(ct);
            await WaitForProbeAsync(admin.Database.GetConnectionString()!, id, 1, ct);
            await admin.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE customers.ModuleOutboxMessages SET LeaseUntil = DATEADD(second, -1, SYSUTCDATETIME())
                WHERE Id = {id}
                """, ct);
            Task<int> newDispatch = DispatchCustomersAsync(second, ct);
            await newOwner.Accepted.Task.WaitAsync(ct);
            oldOwner.Release.TrySetResult();
            Assert.Equal(1, await oldDispatch);
            Assert.Null((await ReadOutboxAsync(admin, id, ct)).DeliveredAt);
            newOwner.Release.TrySetResult();
            Assert.Equal(1, await newDispatch);
            Assert.NotNull((await ReadOutboxAsync(admin, id, ct)).DeliveredAt);
            Assert.Equal(2, (await ReadOutboxAsync(admin, id, ct)).Attempts);
            await WaitForProbeAsync(admin.Database.GetConnectionString()!, id, 2, ct);
        }
        finally
        {
            oldOwner.Release.TrySetResult();
            newOwner.Release.TrySetResult();
            oldObserver.Disconnect();
            newObserver.Disconnect();
        }
    }

    private sealed class PausedOutboxPublish(Guid id) : IPublishObserver
    {
        internal TaskCompletionSource Accepted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PrePublish<T>(PublishContext<T> context) where T : class => Task.CompletedTask;

        public async Task PostPublish<T>(PublishContext<T> context) where T : class
        {
            if (context.MessageId == id)
            {
                Accepted.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
            }
        }

        public Task PublishFault<T>(PublishContext<T> context, Exception exception) where T : class => Task.CompletedTask;
    }

    private static IBusControl CreateProbeBus(Uri rabbit, ushort port, string? queue = null, string? connection = null) =>
        Bus.Factory.CreateUsingRabbitMq(bus =>
        {
            string[] credentials = rabbit.UserInfo.Split(':', 2);
            bus.Host(rabbit.Host, port, rabbit.AbsolutePath.Trim('/'), auth =>
            {
                auth.Username(Uri.UnescapeDataString(credentials[0]));
                auth.Password(Uri.UnescapeDataString(credentials[1]));
            });
            if (queue is not null)
            {
                bus.ReceiveEndpoint(queue, receive => receive.Handler<SharedOutboxProbe>(
                    context => RecordProbeDeliveryAsync(connection!, context)));
            }
        });

    private static async Task RecordProbeDeliveryAsync(string connection, ConsumeContext<SharedOutboxProbe> context)
    {
        await using var sql = new OtherOutboxTestDb(new DbContextOptionsBuilder<OtherOutboxTestDb>()
            .UseSqlServer(connection).Options);
        SharedOutboxProbe message = context.Message;
        string? header = context.Headers.Get<string>("test-header");
        string? routingKey = context.TryGetPayload<RabbitMqBasicConsumeContext>(out RabbitMqBasicConsumeContext? rabbit) ? rabbit.RoutingKey : null;
        await sql.Database.ExecuteSqlInterpolatedAsync($"""
            MERGE [other_outbox_test].[Deliveries] WITH (HOLDLOCK) AS target
            USING (VALUES ({context.MessageId}, {message.Id}, {message.Stream}, {context.CorrelationId},
                {context.ConversationId}, {context.RequestId}, {header}, {routingKey}))
                AS source (Id, LogicalId, Stream, CorrelationId, ConversationId, RequestId, Header, RoutingKey)
            ON target.Id = source.Id
            WHEN MATCHED THEN UPDATE SET Arrivals = Arrivals + 1
            WHEN NOT MATCHED THEN INSERT (Id, LogicalId, Stream, CorrelationId, ConversationId, RequestId, Header, RoutingKey, Arrivals)
                VALUES (source.Id, source.LogicalId, source.Stream, source.CorrelationId, source.ConversationId, source.RequestId,
                    source.Header, source.RoutingKey, 1);
            """, context.CancellationToken);
    }

    private static async Task<bool> HasProbeAsync(string connection, Guid id, CancellationToken ct)
    {
        await using var sql = new OtherOutboxTestDb(new DbContextOptionsBuilder<OtherOutboxTestDb>()
            .UseSqlServer(connection).Options);
        return await sql.Set<ProbeDelivery>().AnyAsync(delivery => delivery.Id == id, ct);
    }

    private static async Task<ProbeDelivery> WaitForProbeAsync(string connection, Guid id, int arrivals, CancellationToken ct)
    {
        await using var sql = new OtherOutboxTestDb(new DbContextOptionsBuilder<OtherOutboxTestDb>()
            .UseSqlServer(connection).Options);
        while (true)
        {
            ProbeDelivery? delivery = await sql.Set<ProbeDelivery>().AsNoTracking()
                .SingleOrDefaultAsync(probe => probe.Id == id && probe.Arrivals >= arrivals, ct);
            if (delivery is not null)
            {
                return delivery;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(70), ct);
        }
    }

    private sealed record SharedOutboxProbe(Guid Id, DateTime OccurredOnUtc, string Stream) : IIntegrationEvent;

    private sealed record OutboxState(bool Exists = false, int Attempts = 0, DateTime? DeliveredAt = null, DateTime? FailedAt = null);

    private sealed record ProbeDelivery(Guid Id, Guid LogicalId, string Stream, Guid? CorrelationId, Guid? ConversationId,
        Guid? RequestId, string? Header, string? RoutingKey, int Arrivals);

    private sealed class HistoricalCustomersOutboxDb(DbContextOptions<HistoricalCustomersOutboxDb> options)
        : ModuleDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("customers");
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomersDbContext).Assembly);
            // Pin table names for this historical fixture after applying the current configurations.
            modelBuilder.Entity<Country>().ToTable("Countries");
            modelBuilder.Entity<CustomerCategory>().ToTable("CustomerCategories");
            modelBuilder.Entity<Customer>().ToTable("Customers");
            modelBuilder.Entity<CustomerCategoryMembership>().ToTable("CustomerCategoryMemberships");
            modelBuilder.Entity<CustomerCreditLedger>().ToTable("CustomerCreditLedgers");
            modelBuilder.Entity<CustomerMembership>().ToTable("CustomerMemberships");
            modelBuilder.Entity<City>().ToTable("Cities");
            modelBuilder.Entity<Province>().ToTable("Provinces");
            modelBuilder.Entity<StoreCategory>().ToTable("StoreCategories");
            modelBuilder.Entity<Store>().ToTable("Stores");
            modelBuilder.Entity<StoreCategoryMembership>().ToTable("StoreCategoryMemberships");
            modelBuilder.Entity<StoreMethodRestriction>().ToTable("StoreMethodRestrictions");
            modelBuilder.Entity<StoreVendorBranch>().ToTable("StoreVendorBranches");
            modelBuilder.MapModuleTransactionalOutbox("customers");
        }
    }

    private sealed class HistoricalCustomersOutboxUnitOfWork(HistoricalCustomersOutboxDb context)
        : EfUnitOfWork<HistoricalCustomersOutboxDb>(context);

    private sealed class OtherOutboxTestModule;

    private sealed class OtherOutboxTestDb(DbContextOptions<OtherOutboxTestDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.MapModuleTransactionalOutbox("other_outbox_test");
            modelBuilder.Entity<ProbeDelivery>().ToTable("Deliveries", "other_outbox_test").HasKey(delivery => delivery.Id);
        }
    }

    private sealed class OutboxBrokerRelay(int destinationPort) : IAsyncDisposable
    {
        private TcpListener? listener;
        private CancellationTokenSource? active;
        private Task? acceptLoop;

        public ushort Port { get; private set; }

        public void Start()
        {
            var incoming = new TcpListener(IPAddress.Loopback, Port);
            incoming.Start();
            Port = (ushort)((IPEndPoint)incoming.LocalEndpoint).Port;
            active = new CancellationTokenSource();
            listener = incoming;
            acceptLoop = AcceptAsync(incoming, active.Token);
        }

        public async Task BlockAsync()
        {
            if (active is null)
            {
                return;
            }

            await active.CancelAsync();
            listener!.Stop();
            try
            {
                await acceptLoop!;
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException)
            {
                // Stopping the listener aborts the pending accept.
            }

            active.Dispose();
            active = null;
        }

        public async ValueTask DisposeAsync() => await BlockAsync();

        private async Task AcceptAsync(TcpListener incoming, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                _ = RelayAsync(await incoming.AcceptTcpClientAsync(ct), ct);
            }
        }

        private async Task RelayAsync(TcpClient inbound, CancellationToken ct)
        {
            using (inbound)
            using (var outbound = new TcpClient())
            {
                try
                {
                    await outbound.ConnectAsync(IPAddress.Loopback, destinationPort, ct);
                    using NetworkStream first = inbound.GetStream();
                    using NetworkStream second = outbound.GetStream();
                    await Task.WhenAny(first.CopyToAsync(second, ct), second.CopyToAsync(first, ct));
                }
                catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException)
                {
                    // Simulate broker unavailability only for the test sender.
                }
            }
        }
    }
}
