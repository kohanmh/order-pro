using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using System.Data;
using System.Data.Common;
using MassTransit;

using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateRegisteredCustomer;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;

using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Identity.IntegrationEvents;
using LegacyInbox = OrderPro.BuildingBlocks.Infrastructure.Inbox.InboxMessage;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private const string ForcedRegistrationFailure = "Customers registration test fails after saving changes.";

    [Fact]
    public Task Standalone_customers_executor_retries_a_real_sql_deadlock_victim() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope victimScope = provider.CreateAsyncScope();
            await using AsyncServiceScope winnerScope = provider.CreateAsyncScope();
            IServiceProvider victimServices = victimScope.ServiceProvider;
            CustomersDbContext victim = victimServices.GetRequiredService<CustomersDbContext>();
            CustomersDbContext winner = winnerScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            await victim.Database.ExecuteSqlRawAsync("""
                CREATE TABLE customers.DeadlockTestRows (Id int NOT NULL PRIMARY KEY, Writes int NOT NULL);
                INSERT INTO customers.DeadlockTestRows VALUES (1, 0), (2, 0);
                """, ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            CancellationToken testToken = timeout.Token;
            var victimHasLock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var winnerHasLock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int calls = 0;
            ITransactionExecutor<ICustomersUnitOfWork> executor =
                victimServices.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();

            async Task CompleteCompetingTransactionAsync()
            {
                await using IDbContextTransaction transaction = await winner.Database.BeginTransactionAsync(testToken);
                await UpdateAsync(winner, 2, testToken);
                winnerHasLock.SetResult();
                await victimHasLock.Task.WaitAsync(testToken);
                await UpdateAsync(winner, 1, testToken);
                await transaction.CommitAsync(testToken);
            }

            Task<Result> retryingWrite = executor.ExecuteAsync(victimServices.GetRequiredService<ICustomersUnitOfWork>(),
                async token =>
                {
                    if (Interlocked.Increment(ref calls) == 1)
                    {
                        await victim.Database.ExecuteSqlRawAsync("SET DEADLOCK_PRIORITY LOW", token);
                        await UpdateAsync(victim, 1, token);
                        victimHasLock.SetResult();
                        await winnerHasLock.Task.WaitAsync(token);
                        await UpdateAsync(victim, 2, token);
                    }
                    else
                    {
                        await UpdateAsync(victim, 1, token);
                        await UpdateAsync(victim, 2, token);
                    }

                    return Result.Success();
                }, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: testToken);

            await Task.WhenAll(retryingWrite, CompleteCompetingTransactionAsync());
            Assert.True((await retryingWrite).IsSuccess);
            Assert.Equal(2, calls);
            Assert.Equal(4, await victim.Database.SqlQueryRaw<int>(
                "SELECT SUM(Writes) AS Value FROM customers.DeadlockTestRows").SingleAsync(testToken));
        });

    private static Task<int> UpdateAsync(CustomersDbContext db, int id, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE customers.DeadlockTestRows SET Writes = Writes + 1 WHERE Id = {id}", cancellationToken);

    [Fact]
    public Task Can_create_inactive_customer_and_replay_through_the_existing_command() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var actor = Guid.NewGuid();
            var command = new CreateCustomerCommand(actor, "Inactive", "Inactive Customer", "inactive-test",
                "", "", IsActive: false);

            Result<Guid> created = await sender.Send(command, ct);
            Assert.True(created.IsSuccess, created.Error.Code);
            Assert.NotEqual(Guid.Empty, created.Value);
            Assert.Equal(created.Value, (await sender.Send(command, ct)).Value);

            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.False((await db.Set<Customer>().SingleAsync(ct)).IsActive);
            Assert.Equal(actor, (await db.Set<CustomerMembership>().SingleAsync(ct)).UserId);
            Assert.Equal(created.Value, (await db.Set<IdempotencyRecord>().SingleAsync(ct)).ResourceId);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Registration_receipts_distinguish_payload_identity_and_the_two_identity_flows(bool mobileFirst) =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var user = Guid.NewGuid();
            var registered = new RegisterUnverifiedCustomerCommand(Guid.NewGuid(), user, "Test", "Account");
            var confirmed = new CreateRegisteredCustomerCommand(user, "Test", "Account", "09120000000", "0000006839");
            if (mobileFirst)
            {
                Assert.True((await sender.Send(confirmed, ct)).IsSuccess);
            }

            Result<Guid> provisional = await sender.Send(registered, ct);
            Assert.True(provisional.IsSuccess);
            Assert.Equal(provisional.Value, (await sender.Send(registered, ct)).Value);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await sender.Send(registered with { FirstName = "Different" }, ct)).Error);

            if (!mobileFirst)
            {
                Assert.True((await sender.Send(confirmed, ct)).IsSuccess);
            }

            Assert.True((await sender.Send(confirmed, ct)).IsSuccess);
            // Distinct domain facts remain distinct. The producer's User.Create raises the fact once.
            Result<Guid> distinct = await sender.Send(registered with { EventId = Guid.NewGuid() }, ct);
            Assert.True(distinct.IsSuccess);
            Assert.NotEqual(provisional.Value, distinct.Value);
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(2, await db.Set<IdempotencyRecord>().CountAsync(ct));
            Assert.Equal(3, await db.Set<CustomerMembership>().CountAsync(row => row.UserId == user, ct));
            Assert.Equal(1, await db.Set<Customer>().CountAsync(row => row.Id == user && row.IsActive, ct));
        });

    [Fact]
    public async Task Production_customers_composition_processes_both_events_on_rabbitmq_with_atomic_sql_effects()
    {
        string? endpoint = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_TEST_RABBITMQ");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(endpoint), "Requires a disposable RabbitMQ vhost for Customers integration tests.");
        var rabbit = new Uri(endpoint);
        Assert.NotEmpty(rabbit.UserInfo);
        Assert.NotEqual("/", rabbit.AbsolutePath);

        var failedUser = Guid.NewGuid();
        var failedMobileUser = Guid.NewGuid();
        var forcedFailure = new FailAfterCustomerSave(failedUser, failedMobileUser);
        var deadlock = new DeadlockOnceAfterCustomerSave();

        string instance = $"customers-remediation-{Guid.NewGuid():N}";
        using var busOptions = new ConfigurationManager();

        await WithDatabaseAsync(async (provider, ct) =>
        {
            IBusControl bus = provider.GetRequiredService<IBusControl>();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(55));
            CancellationToken testToken = timeout.Token;
            await bus.StartAsync(testToken);
            IHostedService worker = GetOutageWorker(provider);
            await worker.StartAsync(testToken);
            try
            {
                var provisionalUser = Guid.NewGuid();
                var provisionalId = Guid.NewGuid();
                var provisional = new UserRegisteredIntegrationEvent(
                    provisionalId, DateTime.UtcNow, provisionalUser, "integration@example.invalid", "Test", "Customer");

                var secondTransportId = Guid.NewGuid();
                await Task.WhenAll(
                    bus.Publish(provisional, pipe => pipe.MessageId = provisionalId, testToken),
                    bus.Publish(provisional, pipe => pipe.MessageId = provisionalId, testToken),
                    bus.Publish(provisional, pipe => pipe.MessageId = secondTransportId, testToken));
                await WaitForDeliveryAsync(provider, [provisionalId, secondTransportId], testToken);

                Guid provisionalCustomer = await CheckInDatabaseAsync(provider, async db =>
                {
                    IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().SingleAsync(row => row.Id == provisionalId, testToken);
                    Assert.Equal($"user-registered:{provisionalId:D}", receipt.IdempotencyKey);
                    Customer customer = await db.Set<Customer>().SingleAsync(row => row.Id == receipt.ResourceId, testToken);
                    Assert.False(customer.IsActive);
                    Assert.Equal(provisionalUser, (await db.Set<CustomerMembership>()
                        .SingleAsync(row => row.CustomerId == customer.Id, testToken)).UserId);
                    Assert.Equal(1, await db.Set<Customer>().CountAsync(testToken));
                    return customer.Id;
                });

                // Expire the transport receipts while preserving the durable business receipt.
                // The host-restart retention regression covers the maintenance job itself.
                await CheckInDatabaseAsync(provider, async db =>
                {
                    Assert.Equal(2, await db.Database.ExecuteSqlInterpolatedAsync($"""
                        DELETE FROM customers.InboxMessages WHERE EventId={provisionalId} AND Status=3
                        """, testToken));
                    return true;
                });

                await bus.Publish(provisional, pipe => pipe.MessageId = provisionalId, testToken);
                await WaitForDeliveryAsync(provider, [provisionalId], testToken);
                await CheckInDatabaseAsync(provider, async db =>
                {
                    Assert.Equal(1, await db.Set<Customer>().CountAsync(testToken));
                    Assert.Equal(provisionalCustomer, (await db.Set<IdempotencyRecord>().SingleAsync(testToken)).ResourceId);
                    return true;
                });

                var mobileUser = Guid.NewGuid();
                var mobileId = Guid.NewGuid();
                var mobileSecond = Guid.NewGuid();
                var confirmed = new CustomerMobileConfirmedIntegrationEvent(mobileId, DateTime.UtcNow, mobileUser,
                    "Test", "Confirmed", "09120000000", "0000006839");
                deadlock.Arm(mobileUser);
                await Task.WhenAll(
                    bus.Publish(confirmed, pipe => pipe.MessageId = mobileId, testToken),
                    bus.Publish(confirmed, pipe => pipe.MessageId = mobileSecond, testToken));
                await WaitForDeliveryAsync(provider, [mobileId, mobileSecond], testToken);
                await CheckInDatabaseAsync(provider, async db =>
                {
                    Assert.True(await db.Set<Customer>().AnyAsync(row => row.Id == mobileUser && row.IsActive, testToken));
                    Assert.Equal(1, await db.Set<CustomerMembership>().CountAsync(row => row.UserId == mobileUser, testToken));
                    Assert.Equal(IsolationLevel.Serializable, deadlock.ObservedIsolation);
                    Assert.Equal(1, deadlock.Failures);
                    return true;
                });

                var failureId = Guid.NewGuid();
                var failure = new UserRegisteredIntegrationEvent(failureId, DateTime.UtcNow, failedUser,
                    "integration@example.invalid", "Test", "Rollback");
                await bus.Publish(failure, pipe => pipe.MessageId = failureId, testToken);
                await WaitForTerminalDeliveryAsync(provider, failureId, testToken);
                var failedMobileId = Guid.NewGuid();
                await bus.Publish(new CustomerMobileConfirmedIntegrationEvent(failedMobileId, DateTime.UtcNow, failedMobileUser,
                    "Test", "Rollback", "09120000002", "0010000008"), pipe => pipe.MessageId = failedMobileId, testToken);
                await WaitForTerminalDeliveryAsync(provider, failedMobileId, testToken);

                var invalidRegistrationId = Guid.NewGuid();
                var invalidRegistrationUser = Guid.NewGuid();
                var invalidMobileId = Guid.NewGuid();
                await bus.Publish(new UserRegisteredIntegrationEvent(invalidRegistrationId, DateTime.UtcNow,
                    invalidRegistrationUser, "integration@example.invalid", "", "Customer"),
                    pipe => pipe.MessageId = invalidRegistrationId, testToken);
                await bus.Publish(new CustomerMobileConfirmedIntegrationEvent(invalidMobileId, DateTime.UtcNow,
                    Guid.Empty, "Test", "Invalid", "09120000003", "1234567890"),
                    pipe => pipe.MessageId = invalidMobileId, testToken);
                await WaitForTerminalDeliveryAsync(provider, invalidRegistrationId, testToken);
                await WaitForTerminalDeliveryAsync(provider, invalidMobileId, testToken);

                await CheckInDatabaseAsync(provider, async db =>
                {
                    Assert.False(await db.Set<CustomerMembership>().AnyAsync(row => row.UserId == failedUser, testToken));
                    Assert.False(await db.Set<IdempotencyRecord>().AnyAsync(row => row.Id == failureId, testToken));
                    Assert.False(await db.Set<CustomerMembership>().AnyAsync(row => row.UserId == failedMobileUser, testToken));
                    Assert.False(await db.Set<CustomerMembership>().AnyAsync(
                        row => row.UserId == invalidRegistrationUser || row.UserId == Guid.Empty, testToken));
                    Assert.False(await db.Set<IdempotencyRecord>().AnyAsync(row => row.Id == invalidRegistrationId, testToken));
                    Assert.Equal(0, await db.Database.SqlQuery<int>($"""
                        SELECT COUNT(*) AS [Value] FROM customers.InboxMessages
                        WHERE MessageId IN ({failureId}, {failedMobileId})
                          AND (Status <> 4 OR Status IS NULL OR ProcessedOnUtc IS NOT NULL)
                        """).SingleAsync(testToken));
                    Assert.Empty(await db.Set<LegacyInbox>().Where(row => row.ProcessedOnUtc == null && row.DeadLetteredAtUtc == null).ToListAsync(testToken));
                    Assert.Equal(2, await db.Set<Customer>().CountAsync(testToken));
                    return true;
                });

                await using AsyncServiceScope direct = provider.CreateAsyncScope();
                ISender sender = direct.ServiceProvider.GetRequiredService<ISender>();
                var directUser = Guid.NewGuid();
                Result result = await sender.Send(new CreateRegisteredCustomerCommand(
                    directUser, "Test", "Direct", "09120000001", "0010000008"), testToken);
                Assert.True(result.IsSuccess, result.Error.Code);
                CustomersDbContext directDb = direct.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Assert.True(await directDb.Set<CustomerMembership>().AnyAsync(row => row.UserId == directUser, testToken));
            }
            finally
            {
                await worker.StopAsync(CancellationToken.None);
                await bus.StopAsync(CancellationToken.None);
            }
        }, services =>
        {
            services.ConfigureDbContext<CustomersDbContext>(options => options.AddInterceptors(forcedFailure, deadlock));

            services.AddMassTransit(configure =>
            {
                CustomersModule.ConfigureConsumers(busOptions)(configure, instance);

                configure.AddConfigureEndpointsCallback((_, endpointConfig) =>
                    endpointConfig.UseMessageRetry(retry =>
                    {
                        retry.Ignore<InvalidOperationException>(exception => exception.Message == ForcedRegistrationFailure);
                        retry.Intervals(100, 300, 500);
                    }));
                configure.SetKebabCaseEndpointNameFormatter();
                configure.UsingRabbitMq((context, busConfig) =>
                {
                    string[] credentials = rabbit.UserInfo.Split(':', 2);
                    busConfig.Host(rabbit.Host, (ushort)rabbit.Port, rabbit.AbsolutePath.Trim('/'), host =>
                    {
                        host.Username(Uri.UnescapeDataString(credentials[0]));
                        host.Password(Uri.UnescapeDataString(credentials[1]));
                    });
                    busConfig.ConfigureEndpoints(context);
                });
            });
        }, configureSettings: configuration =>
        {
            configuration["Customers:Messaging:Unified:Delivery:PollMilliseconds"] = "75";
            configuration["Customers:Messaging:Unified:Delivery:InitialRetryMilliseconds"] = "100";
            configuration["Customers:Messaging:Unified:Delivery:MaxRetryMilliseconds"] = "300";
            configuration["Customers:Messaging:Unified:Delivery:MaxAttempts"] = "3";
        });
    }

    private static async Task<T> CheckInDatabaseAsync<T>(ServiceProvider provider, Func<CustomersDbContext, Task<T>> check)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await check(scope.ServiceProvider.GetRequiredService<CustomersDbContext>());
    }

    private static async Task WaitForDeliveryAsync(ServiceProvider provider, Guid[] messageIds, CancellationToken ct)
    {
        foreach (Guid id in messageIds)
        {
            await WaitUntilUnifiedAsync(() => CheckInDatabaseAsync(provider, async db => await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value] FROM customers.InboxMessages WHERE MessageId={id} AND Status=3
                """).SingleAsync(ct) == 1), ct);
        }
    }

    private static Task WaitForTerminalDeliveryAsync(ServiceProvider provider, Guid id, CancellationToken ct) =>
        WaitUntilUnifiedAsync(() => CheckInDatabaseAsync(provider, async db => await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM customers.InboxMessages
            WHERE MessageId={id} AND Status=4 AND DeadLetteredAtUtc IS NOT NULL AND ProcessedOnUtc IS NULL AND AttemptCount=3
            """).SingleAsync(ct) == 1), ct);

    private sealed class FailAfterCustomerSave(Guid actor, Guid mobileActor) : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<CustomerMembership>()
                .Any(entry => entry.Entity.UserId == actor || entry.Entity.UserId == mobileActor) == true)
            {
                throw new InvalidOperationException(ForcedRegistrationFailure);
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class DeadlockOnceAfterCustomerSave : SaveChangesInterceptor
    {
        private Guid customerId;
        private int failures;
        public int Failures => Volatile.Read(ref failures);
        public IsolationLevel? ObservedIsolation { get; private set; }

        public void Arm(Guid id) => customerId = id;

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            DbContext? context = eventData.Context;
            if (customerId == Guid.Empty || context is null || !context.ChangeTracker.Entries<Customer>()
                .Any(entry => entry.Entity.Id == customerId) || Interlocked.CompareExchange(ref failures, 1, 0) != 0)
            {
                return result;
            }

            DbTransaction transaction = context.Database.CurrentTransaction!.GetDbTransaction();
            ObservedIsolation = transaction.IsolationLevel;
            // SQL Server raises its own deadlock-victim diagnostic, exercising rollback and the broker retry boundary.
            await using DbCommand command = transaction.Connection!.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DECLARE @processId int = @@SPID; RAISERROR (1205, 13, 1, @processId, 4, N'lock');";
            await command.ExecuteNonQueryAsync(cancellationToken);
            return result;
        }
    }
}
