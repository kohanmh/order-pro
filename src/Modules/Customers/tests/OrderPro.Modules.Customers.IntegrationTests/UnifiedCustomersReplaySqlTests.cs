using Microsoft.Data.SqlClient;
using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using System.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.IntegrationEvents;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public async Task Unified_registration_replay_survives_actual_host_restart_and_inbox_retention()
    {
        Uri rabbit = GetOutageRabbit();
        await WithDatabaseAsync(async (owner, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(65));
            CancellationToken token = deadline.Token;
            string connection = GetOutageConnection(owner);
            await using AsyncServiceScope read = owner.CreateAsyncScope();
            CustomersDbContext db = read.ServiceProvider.GetRequiredService<CustomersDbContext>();
            var registration = new UserRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(),
                "retention@example.invalid", "Fixture", "Registration");

            using ILoggerFactory logging = LoggerFactory.Create(_ => { });
            string instanceId = "closure-retention-" + registration.Id.ToString("N");
            Guid resource;
            using (IHost before = CreateRegistrationReplayHost(connection, rabbit, logging, instanceId))
            {
                await before.StartAsync(token);
                try
                {
                    await PublishRegistrationReplayAsync(before, registration, token);
                    await WaitForRegistrationInboxAsync(db, registration.Id, token);
                    resource = (await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(row => row.Id == registration.Id, token))
                        .ResourceId!.Value;
                }
                finally
                {
                    await before.StopAsync(CancellationToken.None);
                }
            }

            Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE customers.InboxMessages SET ProcessedOnUtc=DATEADD(hour,-2,SYSUTCDATETIME())
                WHERE EventId={registration.Id} AND Status=3
                """, token));

            using IHost after = CreateRegistrationReplayHost(connection, rabbit, logging, instanceId);
            await after.StartAsync(token);
            try
            {
                await WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM customers.InboxMessages WHERE EventId={registration.Id}
                    """).SingleAsync(token) == 0, token);
                await PublishRegistrationReplayAsync(after, registration, token);
                await WaitForRegistrationInboxAsync(db, registration.Id, token);
                IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(row => row.Id == registration.Id, token);
                Assert.Equal(resource, receipt.ResourceId);
                Assert.Null(receipt.ExpiresAtUtc);
                Assert.Equal(resource, (await db.Set<Customer>().SingleAsync(token)).Id);
            }
            finally
            {
                await after.StopAsync(CancellationToken.None);
            }
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task Unified_idempotency_reservation_serializes_replay_conflict_and_rollback(bool rollback, bool differentFingerprint) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope firstScope = provider.CreateAsyncScope();
            await using AsyncServiceScope secondScope = provider.CreateAsyncScope();
            CustomersDbContext first = firstScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            CustomersDbContext second = secondScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            var identity = new IdempotencyIdentity("fixture", "reservation-race", Guid.NewGuid().ToString("N"));
            Customer candidate = NewCustomer(Guid.NewGuid());
            Customer contender = NewCustomer(Guid.NewGuid());
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            await using IDbContextTransaction transaction = await first.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            ModuleIdempotencyStore<CustomersDbContext> initial = firstScope.ServiceProvider.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
            ModuleIdempotencyStore<CustomersDbContext>.Reservation reserved = await initial.ReserveAsync(identity, "original", ct);
            Assert.True(reserved.IsNew);
            initial.Complete(reserved, candidate.Id, DateTime.UtcNow);
            first.Set<Customer>().Add(candidate);
            await new CustomersUnitOfWork(first).SaveChangesAsync(ct);

            Task<ModuleIdempotencyStore<CustomersDbContext>.Reservation> competing = CompeteAsync();
            await ready.Task.WaitAsync(ct);
            if (rollback)
            {
                await transaction.RollbackAsync(ct);
            }
            else
            {
                await transaction.CommitAsync(ct);
            }

            ModuleIdempotencyStore<CustomersDbContext>.Reservation result = await competing;
            Assert.Equal(rollback, result.IsNew);
            Assert.Equal(!rollback && differentFingerprint, result.Conflict);
            Guid winner = rollback ? contender.Id : candidate.Id;
            Assert.Equal(winner, result.Record.ResourceId);
            Assert.Equal(winner, (await second.Set<Customer>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.Equal(winner, (await second.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct)).ResourceId);
            return;

            async Task<ModuleIdempotencyStore<CustomersDbContext>.Reservation> CompeteAsync()
            {
                await using IDbContextTransaction rival = await second.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                ModuleIdempotencyStore<CustomersDbContext> store = secondScope.ServiceProvider.GetRequiredService<ModuleIdempotencyStore<CustomersDbContext>>();
                ready.TrySetResult();
                ModuleIdempotencyStore<CustomersDbContext>.Reservation attempt =
                    await store.ReserveAsync(identity, differentFingerprint ? "different" : "original", ct);
                if (attempt.IsNew)
                {
                    store.Complete(attempt, contender.Id, DateTime.UtcNow);
                    second.Set<Customer>().Add(contender);
                    await new CustomersUnitOfWork(second).SaveChangesAsync(ct);
                }

                await rival.CommitAsync(ct);
                return attempt;
            }
        });

    private static IHost CreateRegistrationReplayHost(string connection, Uri rabbit, ILoggerFactory logging, string instanceId)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(new SqlConnectionStringBuilder(connection).InitialCatalog);
        builder.Configuration["ConnectionStrings:WriteDatabase"] = connection;
        builder.Configuration["Customers:Messaging:Unified:Enabled"] = "true";
        builder.Configuration["Customers:Messaging:Unified:ReadLegacyReceipts"] = "false";
        builder.Configuration["Customers:Messaging:Unified:Delivery:DeliveredRetentionHours"] = "1";
        builder.Configuration["Customers:Messaging:Unified:Delivery:PollMilliseconds"] = "75";
        builder.Services.AddLogging();
        builder.Services.AddSingleton(logging);
        builder.Services.AddSingleton<OrderPro.BuildingBlocks.Application.Clock.IDateTimeProvider, TestClock>();
        builder.Services.AddApplication([CustomersModule.ApplicationAssembly]);
        builder.Services.AddCustomersModule(builder.Configuration);
        builder.Services.Configure<MassTransitHostOptions>(settings => settings.WaitUntilStarted = true);
        builder.Services.AddMassTransit(registration =>
        {
            CustomersModule.ConfigureConsumers(builder.Configuration)(registration, instanceId);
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

        return builder.Build();
    }

    private static Task PublishRegistrationReplayAsync(IHost host, UserRegisteredIntegrationEvent registration, CancellationToken ct) =>
        host.Services.GetRequiredService<IBus>().Publish(registration, context => context.MessageId = registration.Id, ct);

    private static Task WaitForRegistrationInboxAsync(CustomersDbContext db, Guid eventId, CancellationToken ct) =>
        WaitUntilUnifiedAsync(async () => await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM customers.InboxMessages WHERE EventId={eventId} AND MessageId={eventId} AND Status=3
            """).SingleAsync(ct) == 1, ct);
}
