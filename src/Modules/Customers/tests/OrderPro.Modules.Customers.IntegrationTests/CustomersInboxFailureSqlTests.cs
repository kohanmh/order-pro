using System.Reflection;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Legacy;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Legacy_failure_remains_unprocessed_and_can_be_requeued_with_the_same_id() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            LegacyMessageProcessor<CustomersDbContext> processor = scope.ServiceProvider.GetRequiredService<LegacyMessageProcessor<CustomersDbContext>>();
            var probe = new InboxFailureProbe(Guid.NewGuid(), DateTime.UtcNow);
            await Task.WhenAll(StoreInNewScopeAsync(provider, probe, ct), StoreInNewScopeAsync(provider, probe, ct));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                processor.StoreInboxAsync(probe with { OccurredOnUtc = probe.OccurredOnUtc.AddSeconds(1) }, ct));

            // Only the intended business contracts are allowed. Unknown records must never be treated as processed.
            await processor.ProcessInboxAsync(typeof(CustomersCommandPersistenceSqlTests).Assembly, [], 1, ct);
            InboxMessage row = await db.Set<InboxMessage>().AsNoTracking().SingleAsync(ct);
            Assert.Equal(probe.Id, row.Id);
            Assert.Null(row.ProcessedOnUtc);
            Assert.NotNull(row.DeadLetteredAtUtc);
            Assert.NotNull(row.Error);
            Assert.Equal(1, row.AttemptCount);
            Assert.True(await processor.RequeueFailedAsync(probe.Id, domainOutbox: false, ct));
            Assert.False(await processor.RequeueFailedAsync(probe.Id, domainOutbox: false, ct));
            row = await db.Set<InboxMessage>().AsNoTracking().SingleAsync(ct);
            Assert.Equal(probe.Id, row.Id);
            Assert.Equal(0, row.AttemptCount);
            Assert.Null(row.DeadLetteredAtUtc);
        }, services => services.AddScoped<LegacyMessageProcessor<CustomersDbContext>>());

    [Fact]
    public Task Legacy_retry_is_persisted_and_competing_workers_process_it_once() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var message = new LegacyRetryProbe(Guid.NewGuid(), DateTime.UtcNow);
            await StoreInNewScopeAsync(provider, message, ct);
            await ProcessInNewScopeAsync(provider, ct);
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            CustomersDbContext db = owner.ServiceProvider.GetRequiredService<CustomersDbContext>();
            InboxMessage first = await db.Set<InboxMessage>().AsNoTracking().SingleAsync(ct);
            Assert.Equal(1, first.AttemptCount);
            Assert.Null(first.ProcessedOnUtc);
            Assert.Null(first.DeadLetteredAtUtc);
            Assert.NotNull(first.NextAttemptAtUtc);
            Assert.Equal(nameof(TimeoutException), first.Error);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE customers.InboxMessages SET NextAttemptAtUtc = SYSUTCDATETIME() WHERE Id = {message.Id}
                """, ct);
            await Task.WhenAll(ProcessInNewScopeAsync(provider, ct), ProcessInNewScopeAsync(provider, ct));
            InboxMessage last = await db.Set<InboxMessage>().AsNoTracking().SingleAsync(ct);
            Assert.Equal(2, last.AttemptCount);
            Assert.NotNull(last.ProcessedOnUtc);
            Assert.Null(last.Error);
            Assert.Equal(2, provider.GetRequiredService<LegacyRetryState>().Calls);
        }, services => services
            .AddScoped<LegacyMessageProcessor<CustomersDbContext>>()
            .AddSingleton<LegacyRetryState>()
            .AddScoped<LegacyRetryHandler>());

    [Fact]
    public async Task Failed_result_rolls_back_even_when_the_broker_handler_returns_normally()
    {
        string? endpoint = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), "Requires an isolated RabbitMQ vhost.");
        var rabbit = new Uri(endpoint);
        Assert.NotEmpty(rabbit.UserInfo);
        Assert.NotEqual("/", rabbit.AbsolutePath);

        await WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            InboxFailureDb db = scope.ServiceProvider.GetRequiredService<InboxFailureDb>();
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            IBusControl bus = provider.GetRequiredService<IBusControl>();
            await bus.StartAsync(timeout.Token);
            try
            {
                var id = Guid.NewGuid();
                await bus.Publish(new InboxFailureProbe(id, DateTime.UtcNow), pipe => pipe.MessageId = id, timeout.Token);
                InboxFailureOutcome outcome = provider.GetRequiredService<InboxFailureOutcome>();
                Assert.Equal(id, await outcome.Fault.Task.WaitAsync(timeout.Token));
                Assert.Equal(0, await db.Set<InboxFailureRow>().CountAsync(timeout.Token));
                Assert.False(await db.Set<InboxState>().AnyAsync(row => row.MessageId == id && row.Consumed != null, timeout.Token));
            }
            finally
            {
                await bus.StopAsync(CancellationToken.None);
            }
        }, services =>
        {
            Assembly handlers = typeof(CustomersCommandPersistenceSqlTests).Assembly;
            services.AddDbContext<InboxFailureDb>((provider, options) => options.UseSqlServer(
                provider.GetRequiredService<CustomersDbContext>().Database.GetConnectionString()));
            services.AddModuleCommandPersistence<InboxFailureDb, IInboxFailureUnitOfWork, InboxFailureUnitOfWork>();
            services.AddModuleInbox<InboxFailureDb, IInboxFailureUnitOfWork>(handlers, consumerOutbox: true);
            services.AddScoped<InboxFailureHandler>();
            services.AddSingleton<InboxFailureOutcome>();
            services.AddMassTransit(configure =>
            {
                configure.ConfigureModuleConsumerOutbox<InboxFailureDb>();
                configure.AddModuleInboxConsumer<InboxFailureDb, IInboxFailureUnitOfWork, InboxFailureProbe>(
                    "inbox-failed-result", "test");
                configure.AddConsumer<InboxFailureFaultConsumer>();
                configure.UsingRabbitMq((context, bus) =>
                {
                    string[] credentials = rabbit.UserInfo.Split(':', 2);
                    bus.Host(rabbit.Host, (ushort)rabbit.Port, rabbit.AbsolutePath.Trim('/'), auth =>
                    {
                        auth.Username(Uri.UnescapeDataString(credentials[0]));
                        auth.Password(Uri.UnescapeDataString(credentials[1]));
                    });
                    bus.ConfigureEndpoints(context);
                });
            });
        });
    }

    private static async Task StoreInNewScopeAsync(ServiceProvider provider, IIntegrationEvent message, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LegacyMessageProcessor<CustomersDbContext>>().StoreInboxAsync(message, ct);
    }

    private static async Task ProcessInNewScopeAsync(ServiceProvider provider, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LegacyMessageProcessor<CustomersDbContext>>()
            .ProcessInboxAsync(typeof(CustomersCommandPersistenceSqlTests).Assembly, [typeof(LegacyRetryProbe)], 1, ct);
    }

    internal sealed record LegacyRetryProbe(Guid Id, DateTime OccurredOnUtc) : IIntegrationEvent;

    internal sealed class LegacyRetryState
    {
        public int Calls;
    }

    internal sealed class LegacyRetryHandler(LegacyRetryState state) : IntegrationEventHandler<LegacyRetryProbe>
    {
        public override Task Handle(LegacyRetryProbe integrationEvent, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref state.Calls) == 1)
            {
                throw new TimeoutException("Test timeout.");
            }

            return Task.CompletedTask;
        }
    }

    internal sealed record InboxFailureProbe(Guid Id, DateTime OccurredOnUtc) : IIntegrationEvent;

    internal sealed class InboxFailureOutcome
    {
        internal TaskCompletionSource<Guid> Fault { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    internal sealed class InboxFailureFaultConsumer(InboxFailureOutcome outcome) : IConsumer<Fault<InboxFailureProbe>>
    {
        public Task Consume(ConsumeContext<Fault<InboxFailureProbe>> context)
        {
            if (context.Message.Exceptions.Any(error => error.Message == "The inbox transaction contains a failed command."))
            {
                outcome.Fault.TrySetResult(context.Message.Message.Id);
            }

            return Task.CompletedTask;
        }
    }

    internal sealed class InboxFailureHandler(InboxFailureDb db, IInboxFailureUnitOfWork unitOfWork,
        ITransactionExecutor<IInboxFailureUnitOfWork> transactions) : IntegrationEventHandler<InboxFailureProbe>
    {
        public override async Task Handle(InboxFailureProbe integrationEvent, CancellationToken cancellationToken = default)
        {
            await transactions.ExecuteAsync(unitOfWork, _ =>
            {
                db.Set<InboxFailureRow>().Add(new InboxFailureRow(integrationEvent.Id));
                return Task.FromResult(Result.Success());
            }, TransactionIsolation.Serializable, cancellationToken);

            var rejectedAggregate = new InboxFailureRow(Guid.NewGuid());
            Result rejected = await transactions.ExecuteAsync(unitOfWork, _ =>
            {
                rejectedAggregate.Stage();
                db.Set<InboxFailureRow>().Add(rejectedAggregate);
                return Task.FromResult(Result.Failure(Error.Conflict("Test.Inbox", "Test rejection")));
            }, TransactionIsolation.Serializable, cancellationToken);
            Assert.True(rejected.IsFailure);
            Assert.Empty(db.ChangeTracker.Entries<InboxFailureRow>());
            Assert.Empty(rejectedAggregate.DomainEvents());
        }
    }

    internal interface IInboxFailureUnitOfWork : ICommandUnitOfWork;

    internal sealed class InboxFailureUnitOfWork(InboxFailureDb context)
        : EfUnitOfWork<InboxFailureDb>(context), IInboxFailureUnitOfWork;

    internal sealed class InboxFailureDb(DbContextOptions<InboxFailureDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("inbox_failure_test");
            modelBuilder.MapModuleConsumerOutbox("inbox_failure_test");
            modelBuilder.Entity<InboxFailureRow>().HasKey(row => row.Id);
        }
    }

    private sealed class InboxFailureRow(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Stage() => Raise(new InboxFailureDomainEvent());
    }

    private sealed class InboxFailureDomainEvent : DomainEvent;
}
