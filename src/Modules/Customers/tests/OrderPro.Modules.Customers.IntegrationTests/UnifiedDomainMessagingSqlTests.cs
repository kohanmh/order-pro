using System.Collections.Concurrent;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_domain_outbox_is_local_and_all_handlers_commit_once_or_roll_back_together()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(50));
            CancellationToken token = deadline.Token;
            var probe = new DomainProcessingProbe();
            string connection = GetOutageConnection(owner);
            await using ServiceProvider first = CreateDomainFixture(connection, rabbit, probe, observe: true);
            await using ServiceProvider second = CreateDomainFixture(connection, rabbit, probe, observe: false);
            await using AsyncServiceScope scope = first.CreateAsyncScope();
            DomainFixtureDb db = scope.ServiceProvider.GetRequiredService<DomainFixtureDb>();
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(token);
            IDomainFixtureUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IDomainFixtureUnitOfWork>();
            var success = new FixtureDomainEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), 0);
            var retry = new FixtureDomainEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), 1);
            var terminal = new FixtureDomainEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), 2);
            var unhandled = new OtherFixtureDomainEvent(Guid.NewGuid(), DateTime.UtcNow);
            var rolledBack = new FixtureDomainEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), 0);

            await using (IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(token))
            {
                db.Add(new FixtureAggregate(rolledBack));
                await unitOfWork.SaveChangesAsync(token);
                Assert.Equal(1, await CountDomainOutboxAsync(db, rolledBack.Id, token));
                await transaction.RollbackAsync(token);
            }

            db.ChangeTracker.Clear();
            db.AddRange(new FixtureAggregate(success), new FixtureAggregate(retry), new FixtureAggregate(terminal), new FixtureAggregate(unhandled));
            await unitOfWork.SaveChangesAsync(token);
            Assert.Equal(4, await db.Set<FixtureAggregate>().CountAsync(token));
            Assert.Equal(0, await CountDomainOutboxAsync(db, rolledBack.Id, token));
            Assert.Equal(0, await CountDomainOutboxAsync(db, unhandled.Id, token));

            IBusControl firstBus = first.GetRequiredService<IBusControl>();
            IBusControl secondBus = second.GetRequiredService<IBusControl>();
            IHostedService firstWorker = GetOutageWorker(first);
            IHostedService secondWorker = GetOutageWorker(second);
            await firstBus.StartAsync(token);
            await secondBus.StartAsync(token);
            try
            {
                await firstWorker.StartAsync(token);
                await secondWorker.StartAsync(token);
                await WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM DomainFixture.OutboxMessages
                    WHERE EventKind=0 AND ((Id={success.Id} AND Status=2 AND AttemptCount=1)
                    OR (Id={retry.Id} AND Status=2 AND AttemptCount=2)
                    OR (Id={terminal.Id} AND Status=6 AND AttemptCount=1 AND ProcessedOnUtc IS NULL))
                    """).SingleAsync(token) == 3, token);

                await WaitUntilUnifiedAsync(() => Task.FromResult(probe.Published.ContainsKey(success.IntegrationId)
                    && probe.Published.ContainsKey(retry.IntegrationId)), token);
                Assert.Equal(4, await db.Set<FixtureDomainEffect>().CountAsync(token));
                Assert.Equal(2, await db.Set<FixtureDomainEffect>().CountAsync(row => row.EventId == success.Id, token));
                Assert.Equal(2, await db.Set<FixtureDomainEffect>().CountAsync(row => row.EventId == retry.Id, token));
                Assert.Equal(0, await CountDomainOutboxAsync(db, terminal.IntegrationId, token));
                Assert.Single(probe.Published, entry => entry.Key == success.IntegrationId && entry.Value == 1);
                Assert.Single(probe.Published, entry => entry.Key == retry.IntegrationId && entry.Value == 1);
                Assert.Equal(2, probe.Published.Count);
            }
            finally
            {
                await secondWorker.StopAsync(CancellationToken.None);
                await firstWorker.StopAsync(CancellationToken.None);
                await secondBus.StopAsync(CancellationToken.None);
                await firstBus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Unified_domain_outbox_claims_due_retry_among_new_arrivals(int headStart)
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, cancellationToken) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(25));
            CancellationToken ct = deadline.Token;
            var probe = new DomainProcessingProbe();
            await using ServiceProvider provider = CreateDomainFixture(GetOutageConnection(owner), rabbit, probe, observe: false, headStart);
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            DomainFixtureDb db = scope.ServiceProvider.GetRequiredService<DomainFixtureDb>();
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(ct);
            IDomainFixtureUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IDomainFixtureUnitOfWork>();
            static FixtureDomainEvent NewEvent() => new(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), 0);
            FixtureDomainEvent retry = NewEvent();
            FixtureDomainEvent first = NewEvent();
            FixtureDomainEvent later = NewEvent();
            db.AddRange(new FixtureAggregate(retry), new FixtureAggregate(first), new FixtureAggregate(later));
            await unitOfWork.SaveChangesAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @now datetime2=SYSUTCDATETIME();
                UPDATE DomainFixture.OutboxMessages SET Status=5, AttemptCount=1,
                    NextAttemptAtUtc=DATEADD(second,-10,@now), OccurredOnUtc=DATEADD(second,-20,@now) WHERE Id={retry.Id};
                UPDATE DomainFixture.OutboxMessages SET OccurredOnUtc=DATEADD(second,-10+{headStart},@now) WHERE Id={first.Id};
                UPDATE DomainFixture.OutboxMessages SET OccurredOnUtc=DATEADD(second,-4,@now) WHERE Id={later.Id};
                """, ct);

            IBusControl bus = provider.GetRequiredService<IBusControl>();
            IHostedService worker = GetOutageWorker(provider);
            await bus.StartAsync(ct);
            try
            {
                await worker.StartAsync(ct);
                for (int batch = 0; batch < 6; batch++)
                {
                    db.Add(new FixtureAggregate(NewEvent()));
                    await unitOfWork.SaveChangesAsync(ct);
                    await Task.Delay(40, ct);
                }

                await WaitUntilUnifiedAsync(() => Task.FromResult(probe.Order.Count == 9), ct);
                Assert.Equal(new[] { retry.Id, first.Id, later.Id }, probe.Order.Take(3));
                await WaitUntilUnifiedAsync(async () => await db.Set<FixtureDomainEffect>().CountAsync(ct) == 18, ct);
            }
            finally
            {
                await worker.StopAsync(CancellationToken.None);
                await bus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    [Fact]
    public async Task Unified_domain_outbox_shutdown_rolls_back_the_claim_and_all_handler_changes()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, cancellationToken) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(25));
            CancellationToken ct = deadline.Token;
            var probe = new DomainProcessingProbe();
            string connection = GetOutageConnection(owner);
            await using ServiceProvider first = CreateDomainFixture(connection, rabbit, probe, observe: false);
            await using ServiceProvider replacement = CreateDomainFixture(connection, rabbit, probe, observe: false);
            await using AsyncServiceScope scope = first.CreateAsyncScope();
            DomainFixtureDb db = scope.ServiceProvider.GetRequiredService<DomainFixtureDb>();
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(ct);
            var item = new FixtureDomainEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), 3);
            db.Add(new FixtureAggregate(item));
            await scope.ServiceProvider.GetRequiredService<IDomainFixtureUnitOfWork>().SaveChangesAsync(ct);

            IBusControl firstBus = first.GetRequiredService<IBusControl>();
            IBusControl replacementBus = replacement.GetRequiredService<IBusControl>();
            IHostedService worker = GetOutageWorker(first);
            IHostedService nextWorker = GetOutageWorker(replacement);
            await firstBus.StartAsync(ct);
            try
            {
                await worker.StartAsync(ct);
                await probe.BlockEntered.Task.WaitAsync(ct);
                await worker.StopAsync(ct);
                Assert.False(await db.Set<FixtureDomainEffect>().AnyAsync(ct));
                Assert.Equal(0, await CountDomainOutboxAsync(db, item.IntegrationId, ct));
                Assert.Equal(1, await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM DomainFixture.OutboxMessages
                    WHERE Id={item.Id} AND Status=0 AND AttemptCount=0
                    """).SingleAsync(ct));

                await replacementBus.StartAsync(ct);
                await nextWorker.StartAsync(ct);
                await WaitUntilUnifiedAsync(async () => await db.Set<FixtureDomainEffect>().CountAsync(ct) == 2, ct);
                Assert.Equal(1, await CountDomainOutboxAsync(db, item.IntegrationId, ct));
            }
            finally
            {
                await nextWorker.StopAsync(CancellationToken.None);
                await worker.StopAsync(CancellationToken.None);
                await replacementBus.StopAsync(CancellationToken.None);
                await firstBus.StopAsync(CancellationToken.None);
            }
        }, poolConnections: true);
    }

    private static ServiceProvider CreateDomainFixture(string connection, Uri rabbit, DomainProcessingProbe probe, bool observe, int headStart = 0)
    {
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddDbContext<DomainFixtureDb>((provider, options) =>
        {
            options.UseSqlServer(connection);
            options.AddModuleDomainOutbox<DomainFixtureDb>(provider);
        });
        services.AddSingleton(probe);
        services.AddScoped<FirstFixtureDomainHandler>();
        services.AddScoped<SecondFixtureDomainHandler>();
        services.AddModuleCommandPersistence<DomainFixtureDb, IDomainFixtureUnitOfWork, DomainFixtureUnitOfWork>();
        var routes = new ModuleMessagingRoutes("domain-fixture");
        routes.AddDomainHandler<FixtureDomainEvent, FirstFixtureDomainHandler>();
        routes.AddDomainHandler<FixtureDomainEvent, SecondFixtureDomainHandler>();
        routes.AddOutgoing<FixtureDomainIntegration>();
        services.AddModuleMessaging<DomainFixture, DomainFixtureDb, IDomainFixtureUnitOfWork>(routes,
            new ModuleMessagingOptions
            {
                FreshHeadStartSeconds = headStart,
                Delivery = new ModuleOutboxOptions { PollMilliseconds = 75, InitialRetryMilliseconds = 75, MaxRetryMilliseconds = 250 }
            }, typeof(DomainFixture).Assembly);
        services.AddMassTransit(registration =>
        {
            if (observe)
            {
                registration.AddConsumer<FixtureDomainIntegrationConsumer>().Endpoint(endpoint => endpoint.InstanceId = Guid.NewGuid().ToString("N"));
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

    private static Task<int> CountDomainOutboxAsync(DomainFixtureDb context, Guid id, CancellationToken ct) =>
        context.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM DomainFixture.OutboxMessages WHERE Id={id}
            """).SingleAsync(ct);

    internal sealed class DomainFixture;

    internal interface IDomainFixtureUnitOfWork : ICommandUnitOfWork;

    internal sealed class DomainFixtureUnitOfWork(DomainFixtureDb db) : EfUnitOfWork<DomainFixtureDb>(db), IDomainFixtureUnitOfWork;

    internal sealed class DomainFixtureDb(DbContextOptions<DomainFixtureDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("DomainFixture");
            modelBuilder.ConfigureModuleMessaging("DomainFixture");
            modelBuilder.Entity<FixtureAggregate>().HasKey(row => row.Id);
            modelBuilder.Entity<FixtureDomainEffect>().HasKey(row => new { row.EventId, row.Handler });
        }
    }

    internal sealed class FixtureAggregate : AggregateRoot<Guid>
    {
        private FixtureAggregate() { }

        internal FixtureAggregate(IDomainEvent domainEvent) : base(Guid.NewGuid()) => Raise(domainEvent);
    }

    internal sealed record FixtureDomainEffect(Guid EventId, string Handler);
    internal sealed record FixtureDomainEvent(Guid Id, DateTime OccurredOnUtc, Guid IntegrationId, int Mode) : IDomainEvent;
    internal sealed record OtherFixtureDomainEvent(Guid Id, DateTime OccurredOnUtc) : IDomainEvent;
    internal sealed record FixtureDomainIntegration(Guid Id, DateTime OccurredOnUtc) : IIntegrationEvent;

    internal sealed class FirstFixtureDomainHandler(DomainFixtureDb db, ITransactionalEventPublisher<DomainFixture> publisher)
        : DomainEventHandler<FixtureDomainEvent>
    {
        public override Task Handle(FixtureDomainEvent domainEvent, CancellationToken cancellationToken = default)
        {
            db.Add(new FixtureDomainEffect(domainEvent.Id, "first"));
            return publisher.PublishAsync(new FixtureDomainIntegration(domainEvent.IntegrationId, domainEvent.OccurredOnUtc), cancellationToken);
        }
    }

    internal sealed class SecondFixtureDomainHandler(DomainFixtureDb db, DomainProcessingProbe probe)
        : DomainEventHandler<FixtureDomainEvent>
    {
        public override Task Handle(FixtureDomainEvent domainEvent, CancellationToken cancellationToken = default)
        {
            probe.Order.Enqueue(domainEvent.Id);
            db.Add(new FixtureDomainEffect(domainEvent.Id, "second"));
            if (domainEvent.Mode == 2)
            {
                throw new JsonException("Fixture permanent failure.");
            }

            if (domainEvent.Mode == 1 && probe.FailOnce.TryAdd(domainEvent.Id, 0))
            {
                throw new InvalidOperationException("Fixture retryable failure.");
            }

            if (domainEvent.Mode == 3 && probe.BlockEntered.TrySetResult())
            {
                return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            return Task.CompletedTask;
        }
    }

    internal sealed class DomainProcessingProbe
    {
        internal ConcurrentDictionary<Guid, int> Published { get; } = new();
        internal ConcurrentDictionary<Guid, byte> FailOnce { get; } = new();
        internal ConcurrentQueue<Guid> Order { get; } = new();
        internal TaskCompletionSource BlockEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    internal sealed class FixtureDomainIntegrationConsumer(DomainProcessingProbe probe) : IConsumer<FixtureDomainIntegration>
    {
        public Task Consume(ConsumeContext<FixtureDomainIntegration> context)
        {
            probe.Published.AddOrUpdate(context.Message.Id, 1, static (_, count) => count + 1);
            return Task.CompletedTask;
        }
    }
}
