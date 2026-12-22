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

    private static ServiceProvider CreateDomainFixture(string connection, Uri rabbit, DomainProcessingProbe probe, bool observe)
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
            db.Add(new FixtureDomainEffect(domainEvent.Id, "second"));
            if (domainEvent.Mode == 2)
            {
                throw new JsonException("Fixture permanent failure.");
            }

            if (domainEvent.Mode == 1 && probe.FailOnce.TryAdd(domainEvent.Id, 0))
            {
                throw new InvalidOperationException("Fixture retryable failure.");
            }

            return Task.CompletedTask;
        }
    }

    internal sealed class DomainProcessingProbe
    {
        internal ConcurrentDictionary<Guid, int> Published { get; } = new();
        internal ConcurrentDictionary<Guid, byte> FailOnce { get; } = new();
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
