using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Pricing.PublicApi;
using OrderPro.Modules.Customers.Bootstrapper;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public Task Idem07_credit_identical_workers_commit_one_ledger_and_preserve_receipt(int workers)
    {
        var gate = new Idem07TransactionGate(workers);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            CancellationToken token = timeout.Token;
            Guid customerId = Guid.NewGuid(), otherId = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer customer = NewCustomer(customerId);
                Assert.True(customer.SetCreditLimit(100).IsSuccess);
                db.AddRange(customer, NewCustomer(otherId));
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(token);
            }
            var command = new AdjustCustomerCreditCommand(Guid.NewGuid(), customerId, 25m, "Fixture", Guid.NewGuid().ToString("N"));
            gate.Armed = true;
            Result[] outcomes = await Task.WhenAll(Enumerable.Range(0, workers)
                .Select(_ => SendAdjustmentInScopeAsync(provider, command, token)));
            Assert.Equal(workers, gate.IndependentConnections);
            Assert.All(outcomes, outcome => Assert.True(outcome.IsSuccess, outcome.Error.Code));
            gate.Armed = false;
            IdempotencyRecord first;
            Guid ledgerId;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext read = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer saved = await read.Set<Customer>().AsNoTracking().SingleAsync(row => row.Id == customerId, token);
                Assert.Equal(25m, saved.CurrentCredit);
                Assert.Equal(0m, (await read.Set<Customer>().AsNoTracking().SingleAsync(row => row.Id == otherId, token)).CurrentCredit);
                CustomerCreditLedger ledger = await read.Set<CustomerCreditLedger>().AsNoTracking().SingleAsync(token);
                Assert.Equal(25m, ledger.BalanceAfter);
                ledgerId = ledger.Id;
                first = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(token);
                Assert.Equal(("customers.adjust-credit", "module", command.IdempotencyKey), (first.OperationName, first.ScopeKey, first.IdempotencyKey));
                Assert.Equal(ledger.Id, first.ResourceId);
                Assert.Equal(1, first.ResultVersion);
                Assert.Null(first.Result);
                Assert.NotNull(first.CompletedAtUtc);
                Assert.StartsWith("v2:", first.Fingerprint, StringComparison.Ordinal);
                Assert.Equal(0, await read.Set<OutboxMessage>().CountAsync(token));
            }

            // Treat the first response as lost: the worker scopes have all been disposed.
            Assert.True((await SendAdjustmentInScopeAsync(provider, command, token)).IsSuccess);
            foreach (AdjustCustomerCreditCommand different in new[] {
                command with { TargetBalance = 35m }, command with { CustomerId = otherId },
                command with { ActorUserId = Guid.NewGuid() }, command with { Description = "Different" } })
            {
                Assert.Equal(CustomerErrors.CreditIdempotencyConflict,
                    (await SendAdjustmentInScopeAsync(provider, different, token)).Error);
            }
            await using AsyncServiceScope final = provider.CreateAsyncScope();
            CustomersDbContext proof = final.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(ledgerId, (await proof.Set<CustomerCreditLedger>().AsNoTracking().SingleAsync(token)).Id);
            IdempotencyRecord last = await proof.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(token);
            Assert.Equal((first.Id, first.Fingerprint, first.CompletedAtUtc, first.ResourceId, first.ResultVersion, first.Result),
                (last.Id, last.Fingerprint, last.CompletedAtUtc, last.ResourceId, last.ResultVersion, last.Result));
            Assert.Equal(2, await proof.Set<Customer>().CountAsync(token));
            Assert.Equal(0, await proof.Set<OutboxMessage>().CountAsync(token));
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(gate)));
    }

    private sealed class Idem07TransactionGate(int workers) : DbTransactionInterceptor
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly System.Collections.Concurrent.ConcurrentDictionary<DbConnection, byte> connections = new();
        private int starts;
        public bool Armed { get; set; }
        public int IndependentConnections => connections.Count;

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.IsolationLevel == IsolationLevel.Serializable)
            {
                connections.TryAdd(connection, 0);
                if (Interlocked.Increment(ref starts) >= workers)
                {
                    release.TrySetResult();
                }
                await release.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }

    [Theory]
    [InlineData("reservation")]
    [InlineData("business-result")]
    [InlineData("exception")]
    [InlineData("secondary-cancel")]
    [InlineData("ignored-secondary-conflict")]
    [InlineData("connection-loss")]
    public Task Idem07_failure_windows_roll_back_all_evidence_and_retry(string phase)
    {
        var disconnect = new Idem07DisconnectBeforeCommit();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(40));
            CancellationToken token = deadline.Token;
            var resource = Guid.NewGuid();
            const string key = "recover";
            int stages = 0;
            async Task<Result> Execute(string? failure)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                IdempotencyOperation<CustomersWriteModule> Primary(string operation) =>
                    new(operation, key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(resource));
                return await tx.ExecuteAsync(services.GetRequiredService<ICustomersUnitOfWork>(), inner =>
                    executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(Primary("customers.fixture-07-primary"),
                        IdempotencyStorage.NoResponse()), async (reservations, stageToken) =>
                    {
                        Interlocked.Increment(ref stages);
                        if (failure == "reservation")
                        {
                            return Result.Failure(CustomerErrors.IdempotencyConflict);
                        }
                        Assert.True((await reservations.ReserveAdditionalAsync(Primary("customers.fixture-07-secondary"),
                            IdempotencySecondaryCompletion.ForResource(resource), stageToken)).IsSuccess);
                        Assert.True((await reservations.ReserveAdditionalAsync(Primary("customers.fixture-07-noresponse"),
                            IdempotencySecondaryCompletion.WithoutResponse(), stageToken)).IsSuccess);
                        db.Add(NewCustomer(resource));
                        db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                        if (failure == "business-result")
                        {
                            return Result.Failure(CustomerErrors.IdempotencyConflict);
                        }
                        if (failure == "exception")
                        {
                            throw new InvalidOperationException("fixture error");
                        }
                        if (failure == "secondary-cancel")
                        {
                            await cancellation.CancelAsync();
                            stageToken.ThrowIfCancellationRequested();
                        }
                        if (failure == "ignored-secondary-conflict")
                        {
                            Assert.True((await reservations.ReserveAdditionalAsync(Primary("customers.fixture-07-secondary"), stageToken)).IsFailure);
                        }
                        if (failure == "connection-loss")
                        {
                            disconnect.Armed = true;
                        }
                        return Result.Success();
                    }, inner), TransactionIsolation.Serializable, cancellation.Token);
            }

            if (phase == "exception")
            {
                Assert.Equal("fixture error", (await Assert.ThrowsAsync<InvalidOperationException>(() => Execute(phase))).Message);
            }
            else if (phase == "secondary-cancel")
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Execute(phase));
            }
            else if (phase == "connection-loss")
            {
                Exception? error = await Record.ExceptionAsync(() => Execute(phase));
                Assert.NotNull(error);
                Assert.True(disconnect.Closed);
                Assert.Equal((1, 3, 1), disconnect.PendingRows);
            }
            else
            {
                Assert.True((await Execute(phase)).IsFailure);
            }

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<Customer>().AsNoTracking().ToListAsync(token));
                Assert.Empty(await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(token));
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(token));
            });
            Assert.True((await Execute(null)).IsSuccess);
            Assert.True((await Execute(null)).IsSuccess);
            Assert.Equal(2, stages);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(resource, (await db.Set<Customer>().AsNoTracking().SingleAsync(token)).Id);
                Assert.Single(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(token));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(token);
                Assert.Equal(3, receipts.Count);
                Assert.All(receipts, row => Assert.NotNull(row.CompletedAtUtc));
                Assert.Single(receipts, row => row.ResultVersion == 1 && row.ResourceId == resource);
                Assert.Equal(2, receipts.Count(row => row.ResultVersion == 2 && row.ResourceId is null && row.Result is null));
                Assert.Single(receipts.Select(row => row.CompletedAtUtc).Distinct());
            });
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(disconnect)));
    }

    private sealed class Idem07DisconnectBeforeCommit : DbTransactionInterceptor
    {
        public bool Armed { get; set; }
        public bool Closed { get; private set; }
        public (int Customers, int Receipts, int Outbox) PendingRows { get; private set; }
        public int PendingCreditLedgers { get; private set; }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (!Armed)
            {
                return result;
            }
            Armed = false;
            DbConnection connection = transaction.Connection!;
            await using (DbCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    SELECT (SELECT COUNT(*) FROM customers.Customers),
                           (SELECT COUNT(*) FROM customers.IdempotencyRecords WHERE CompletedAtUtc IS NOT NULL),
                           (SELECT COUNT(*) FROM customers.OutboxMessages),
                           (SELECT COUNT(*) FROM customers.CustomerCreditLedgers)
                    """;
                await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                Assert.True(await reader.ReadAsync(cancellationToken));
                PendingRows = (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
                PendingCreditLedgers = reader.GetInt32(3);
            }
            // Close only this fixture-owned, non-pooled SQL connection after all writes; the server rolls back.
            await connection.CloseAsync();
            Closed = connection.State == ConnectionState.Closed;
            return result;
        }
    }

    [Fact]
    public Task Idem07_serialized_unicode_payload_boundaries_are_atomic() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var contract = new IdempotencyResponse<string>(3, (JsonTypeInfo<string>)JsonSerializerOptions.Default.GetTypeInfo(typeof(string)));
            const string prefix = "فارسی \"\\ 😀";
            string Value(int length) => prefix + new string('x', length - JsonSerializer.Serialize(prefix).Length);
            foreach ((int size, int? limit, bool accepted) in new (int, int?, bool)[]
                { (1999, null, true), (2000, null, true), (2001, null, false), (5000, null, false), (120, 120, true), (121, 120, false) })
            {
                string value = Value(size);
                Assert.Equal(size, JsonSerializer.Serialize(value).Length);
                string key = $"unicode-{size}";
                var resource = Guid.NewGuid();
                async Task<Result> Execute()
                {
                    await using AsyncServiceScope scope = provider.CreateAsyncScope();
                    IServiceProvider services = scope.ServiceProvider;
                    CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                    var op = new IdempotencyOperation<CustomersWriteModule>("customers.fixture-07-unicode", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(value));
                    var secondary = new IdempotencyOperation<CustomersWriteModule>("customers.fixture-07-unicode-secondary", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(value));
                    return await services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>().ExecuteAsync(
                        services.GetRequiredService<ICustomersUnitOfWork>(), async token =>
                            await services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>().ExecuteAsync(
                                IdempotencyExecution<CustomersWriteModule>.Typed(op, IdempotencyStorage.Snapshot(contract, limit)), async (reservation, inner) =>
                                {
                                    Assert.True((await reservation.ReserveAdditionalAsync(secondary, IdempotencySecondaryCompletion.ForResource(resource), inner)).IsSuccess);
                                    db.Add(NewCustomer(resource));
                                    db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                                    return Result.Success(value);
                                }, token), TransactionIsolation.Serializable, ct);
                }
                if (accepted)
                {
                    Assert.Equal(value, ((Result<string>)await Execute()).Value);
                    Assert.Equal(value, ((Result<string>)await Execute()).Value);
                }
                else
                {
                    await Assert.ThrowsAsync<InvalidOperationException>(Execute);
                }
                await VerifyCommandStateAsync(provider, async db =>
                {
                    List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().AsNoTracking().Where(row => row.IdempotencyKey == key).ToListAsync(ct);
                    Assert.Equal(accepted ? 2 : 0, receipts.Count);
                    Assert.Equal(accepted, await db.Set<Customer>().AnyAsync(row => row.Id == resource, ct));
                    if (accepted)
                    {
                        IdempotencyRecord receipt = Assert.Single(receipts, row => row.ResultVersion == 3);
                        Assert.Null(receipt.ResourceId);
                        Assert.Equal(JsonSerializer.Serialize(value), receipt.Result);
                        int bytes = await db.Database.SqlQuery<int>($"""
                            SELECT DATALENGTH(Result) AS [Value] FROM customers.IdempotencyRecords WHERE Id={receipt.Id}
                            """).SingleAsync(ct);
                        Assert.Equal(2 * size, bytes);
                    }
                });
            }
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(3, await db.Set<Customer>().CountAsync(ct));
                Assert.Equal(6, await db.Set<IdempotencyRecord>().CountAsync(ct));
                Assert.Equal(3, await db.Set<OutboxMessage>().CountAsync(ct));
                Assert.False(db.Database.HasPendingModelChanges());
            });
        });

    [Fact]
    public Task Idem07_migrated_schema_and_independent_provider_lost_response_replay() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Empty(await read.Database.GetPendingMigrationsAsync(ct));
            Assert.False(read.Database.HasPendingModelChanges());
            int columns = await read.Database.SqlQueryRaw<int>("""
                SELECT COUNT(*) AS [Value] FROM sys.columns c
                WHERE c.object_id=OBJECT_ID('customers.IdempotencyRecords')
                AND ((c.name='OperationName' AND c.max_length=200 AND c.is_nullable=0)
                  OR (c.name IN ('ScopeKey','IdempotencyKey') AND c.max_length=320 AND c.is_nullable=0)
                  OR (c.name='Fingerprint' AND c.max_length=64 AND TYPE_NAME(c.user_type_id)='varchar' AND c.is_nullable=0)
                  OR (c.name='Result' AND c.max_length=4000 AND TYPE_NAME(c.user_type_id)='nvarchar' AND c.is_nullable=1)
                  OR (c.name='ResourceId' AND TYPE_NAME(c.user_type_id)='uniqueidentifier' AND c.is_nullable=1)
                  OR (c.name='ResultVersion' AND TYPE_NAME(c.user_type_id)='int' AND c.is_nullable=0)
                  OR (c.name='CreatedAtUtc' AND c.is_nullable=0)
                  OR (c.name='CompletedAtUtc' AND c.is_nullable=1))
                """).SingleAsync(ct);
            Assert.Equal(9, columns);
            Assert.Equal(1, await read.Database.SqlQueryRaw<int>("""
                SELECT COUNT(*) AS [Value] FROM sys.indexes i
                WHERE i.object_id=OBJECT_ID('customers.IdempotencyRecords') AND i.is_primary_key=1
                """).SingleAsync(ct));
            Assert.Equal(1, await read.Database.SqlQueryRaw<int>("""
                SELECT COUNT(*) AS [Value] FROM sys.indexes i
                WHERE i.object_id=OBJECT_ID('customers.IdempotencyRecords') AND i.is_unique=1 AND i.is_primary_key=0
                AND (SELECT COUNT(*) FROM sys.index_columns ic WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)=3
                AND NOT EXISTS (SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
                    WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0
                    AND NOT ((ic.key_ordinal=1 AND c.name='OperationName') OR (ic.key_ordinal=2 AND c.name='ScopeKey') OR (ic.key_ordinal=3 AND c.name='IdempotencyKey')))
                """).SingleAsync(ct));

            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(read.Database.GetDbConnection().Database),
                ["ConnectionStrings:WriteDatabase"] = read.Database.GetConnectionString()
            };
            ServiceProvider CreateIndependentProvider() => new ServiceCollection()
                .AddLogging().AddSingleton<InsertOutboxMessagesInterceptor>()
                .AddSingleton<IDateTimeProvider, TestClock>()
                .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application")])
                .AddCustomersModule(configuration).BuildServiceProvider();
            var command = new CreateCustomerCommand(Guid.NewGuid(), "IDEM07", "Fixture", "idem07-lost-response", "", "");
            Guid original;
            await using (ServiceProvider initial = CreateIndependentProvider())
            {
                original = (await SendCommandAsync(initial, command, ct)).Value;
            }
            IdempotencyRecord before = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
            Assert.Equal(original, before.ResourceId);
            Assert.Equal(original, (await read.Set<Customer>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.NotNull(before.CompletedAtUtc);
            // The first provider and all of its scopes are gone; only SQL state survives.
            await using (ServiceProvider restarted = CreateIndependentProvider())
            {
                Assert.Equal(original, (await SendCommandAsync(restarted, command, ct)).Value);
                Assert.Equal(CustomerErrors.IdempotencyConflict,
                    (await SendCommandAsync(restarted, command with { Name = "Different" }, ct)).Error);
            }
            IdempotencyRecord after = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
            Assert.Equal((before.Id, before.Fingerprint, before.CompletedAtUtc, before.ResourceId, before.ResultVersion, before.Result),
                (after.Id, after.Fingerprint, after.CompletedAtUtc, after.ResourceId, after.ResultVersion, after.Result));
            Assert.Single(await read.Set<Customer>().AsNoTracking().ToListAsync(ct));
            Assert.Empty(await read.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, useMigrations: true);

    [Fact]
    public Task Idem07_store_preflight_rejection_exception_and_cancellation_leave_no_receipt()
    {
        var ordering = new Idem07OrderingPreparation();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var customer = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                db.Add(NewCustomer(customer));
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            var command = new CreateStoreCommand(Guid.NewGuid(), customer, "Preparation fixture", "IDEM07PRE", "idem07-preflight");
            Assert.Equal(CustomerErrors.OrderingMethodsUnavailable, (await SendCommandAsync(provider, command, ct)).Error);
            ordering.Phase = 1;
            Assert.Equal("fixture preparation exception", (await Assert.ThrowsAsync<InvalidOperationException>(
                () => SendCommandAsync(provider, command, ct))).Message);
            ordering.Phase = 2;
            using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                Task<Result<Guid>> pending = SendCommandAsync(provider, command, cancel.Token);
                try
                {
                    await ordering.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
                }
                finally
                {
                    await cancel.CancelAsync();
                }
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            }
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<Store>().AsNoTracking().ToListAsync(ct));
                Assert.Empty(await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            });
            ordering.Phase = 3;
            Guid original = (await SendCommandAsync(provider, command, ct)).Value;
            using (var cancelledAfterCommit = new CancellationTokenSource())
            {
                await cancelledAfterCommit.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendCommandAsync(provider, command, cancelledAfterCommit.Token));
            }
            Assert.Equal(original, (await SendCommandAsync(provider, command, ct)).Value);
            Assert.Equal(4, ordering.Calls);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(original, (await db.Set<Store>().AsNoTracking().SingleAsync(ct)).Id);
                IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
                Assert.Equal(original, receipt.ResourceId);
                Assert.NotNull(receipt.CompletedAtUtc);
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            });
        }, services => services.AddSingleton<IOrderingMethodsClient>(ordering));
    }

    private sealed class Idem07OrderingPreparation : IOrderingMethodsClient
    {
        public int Phase { get; set; }
        public int Calls { get; private set; }
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource never = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<OrderingMethodValidationResult> ValidateAsync(IReadOnlyCollection<Guid> paymentMethodIds,
            IReadOnlyCollection<Guid> deliveryMethodIds, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Phase == 0)
            {
                return new(false, false, false);
            }
            if (Phase == 1)
            {
                throw new InvalidOperationException("fixture preparation exception");
            }
            if (Phase == 2)
            {
                Entered.TrySetResult();
                await never.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }
            return new(true, true, true);
        }
    }

    [Fact]
    public Task Idem07_credit_disconnect_rolls_back_balance_ledger_and_receipt()
    {
        var disconnect = new Idem07DisconnectBeforeCommit();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var id = Guid.NewGuid();
            var command = new AdjustCustomerCreditCommand(Guid.NewGuid(), id, 25m, "Fixture", "idem07-credit-rollback");
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer customer = NewCustomer(id);
                Assert.True(customer.SetCreditLimit(100).IsSuccess);
                db.Add(customer);
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            disconnect.Armed = true;
            Exception? error = await Record.ExceptionAsync(() => SendAdjustmentInScopeAsync(provider, command, ct));
            Assert.NotNull(error);
            Assert.True(disconnect.Closed);
            Assert.Equal(1, disconnect.PendingCreditLedgers);
            Assert.Equal((1, 1, 0), disconnect.PendingRows);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(0m, (await db.Set<Customer>().AsNoTracking().SingleAsync(ct)).CurrentCredit);
                Assert.Empty(await db.Set<CustomerCreditLedger>().AsNoTracking().ToListAsync(ct));
                Assert.Empty(await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct));
            });
            Assert.True((await SendAdjustmentInScopeAsync(provider, command, ct)).IsSuccess);
            Assert.True((await SendAdjustmentInScopeAsync(provider, command, ct)).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(25m, (await db.Set<Customer>().AsNoTracking().SingleAsync(ct)).CurrentCredit);
                CustomerCreditLedger ledger = await db.Set<CustomerCreditLedger>().AsNoTracking().SingleAsync(ct);
                Assert.Equal(ledger.Id, (await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct)).ResourceId);
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            });
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(disconnect)));
    }

    [Fact]
    public Task Idem07_historical_credit_ledger_replays_without_applying_balance_again() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var id = Guid.NewGuid();
            var command = new AdjustCustomerCreditCommand(Guid.NewGuid(), id, 25m, "Legacy adjustment", "idem07-legacy-credit");
            Guid originalLedger;
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                Customer customer = NewCustomer(id);
                Assert.True(customer.SetCreditLimit(100).IsSuccess);
                Result<CustomerCreditLedger> original = customer.ApplyCreditMutation(CreditChangeType.Adjust,
                    command.TargetBalance, null, command.ActorUserId, command.Description, command.IdempotencyKey, DateTime.UtcNow);
                Assert.True(original.IsSuccess);
                originalLedger = original.Value.Id;
                db.Add(customer);
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(25m, (await db.Set<Customer>().AsNoTracking().SingleAsync(ct)).CurrentCredit);
                Assert.Equal(originalLedger, (await db.Set<CustomerCreditLedger>().AsNoTracking().SingleAsync(ct)).Id);
                Assert.Empty(await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct));
            });
            Assert.True((await SendAdjustmentInScopeAsync(provider, command, ct)).IsSuccess);
            Assert.Equal(CustomerErrors.CreditIdempotencyConflict,
                (await SendAdjustmentInScopeAsync(provider, command with { TargetBalance = 40m }, ct)).Error);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(25m, (await db.Set<Customer>().AsNoTracking().SingleAsync(ct)).CurrentCredit);
                Assert.Equal(originalLedger, (await db.Set<CustomerCreditLedger>().AsNoTracking().SingleAsync(ct)).Id);
                IdempotencyRecord receipt = await db.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
                Assert.Equal(originalLedger, receipt.ResourceId);
                Assert.NotNull(receipt.CompletedAtUtc);
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            });
        });

    [Theory]
    [InlineData("customers.create-my-store")]
    [InlineData("customers.consume-store-verification")]
    [InlineData("completion")]
    public Task Idem07_my_store_interrupted_reservations_release_keys_without_cache_cleanup(string phase)
    {
        var fault = new Idem07RegistrationFault(phase);
        var inquiry = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
        IPricingQueryApi pricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var customer = Guid.NewGuid();
            var actor = Guid.NewGuid();
            var operation = Guid.NewGuid();
            var verification = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                db.AddRange(NewCustomer(customer), CustomerMembership.Create(actor, customer));
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            inquiry.Set(new(verification, customer, actor, "1234567890", "Address", 35.5m, 51.5m, null, null, null, DateTime.UtcNow.AddMinutes(10)));
            var command = new CreateMyStoreCommand(actor, customer, operation, "Fixture store", "1234567890", null, null, null, verification);
            Assert.Equal("fixture reservation interruption", (await Assert.ThrowsAsync<InvalidOperationException>(
                () => SendCommandAsync(provider, command, ct))).Message);
            Assert.True(fault.Fired);
            Assert.NotNull(await inquiry.GetAsync(verification, ct));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<Store>().AsNoTracking().ToListAsync(ct));
                Assert.Empty(await db.Set<StoreVendorBranch>().AsNoTracking().ToListAsync(ct));
                Assert.Empty(await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct));
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            });
            Result<CreateMyStoreResponse> accepted = await SendCommandAsync(provider, command, ct);
            Assert.Equal(operation, accepted.Value.StoreId);
            Assert.Null(await inquiry.GetAsync(verification, ct));
            ((StoreRegistrationSqlTests.PricingStub)pricing).DuplicateMatchForVendor = true;
            inquiry.Set(new(verification, customer, actor, "1234567890", "Address", 35.5m, 51.5m, null, null, null, DateTime.UtcNow.AddMinutes(-1)));
            int calls = ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls, postalCalls = inquiry.ReadCount;
            Result<CreateMyStoreResponse> replay = await SendCommandAsync(provider, command, ct);
            Assert.Equal(operation, replay.Value.StoreId);
            Assert.Equal(accepted.Value.Coverage.ToArray(), replay.Value.Coverage.ToArray());
            Assert.Equal(calls, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(postalCalls, inquiry.ReadCount);
            Assert.Equal(CustomerErrors.IdempotencyConflict,
                (await SendCommandAsync(provider, command with { VerificationId = Guid.NewGuid() }, ct)).Error);
            Assert.Equal(calls, ((StoreRegistrationSqlTests.PricingStub)pricing).CoverageCalls);
            Assert.Equal(postalCalls, inquiry.ReadCount);
            // Recreate composition with an empty cache and a different pricing provider.
            await using AsyncServiceScope settingsScope = provider.CreateAsyncScope();
            CustomersDbContext settingsDb = settingsScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:ReadDatabase"] = CustomersSqlFixture.ReadConnectionString(settingsDb.Database.GetDbConnection().Database),
                ["ConnectionStrings:WriteDatabase"] = settingsDb.Database.GetConnectionString()
            };
            IPricingQueryApi newPricing = DispatchProxy.Create<IPricingQueryApi, StoreRegistrationSqlTests.PricingStub>();
            var newInquiry = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
            await using (ServiceProvider recreated = new ServiceCollection()
                .AddLogging().AddSingleton<InsertOutboxMessagesInterceptor>()
                .AddSingleton<IDateTimeProvider, TestClock>()
                .AddSingleton<IPricingCoverageApi>(newPricing)
                .AddApplication([System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application")])
                .AddCustomersModule(configuration)
                .AddSingleton<IMyStorePostalInquiryStore>(newInquiry).BuildServiceProvider())
            {
                Result<CreateMyStoreResponse> recovered = await SendCommandAsync(recreated, command, ct);
                Assert.Equal(operation, recovered.Value.StoreId);
                Assert.Equal(accepted.Value.Coverage.ToArray(), recovered.Value.Coverage.ToArray());
                Assert.Equal(0, ((StoreRegistrationSqlTests.PricingStub)newPricing).CoverageCalls);
                Assert.Equal(0, newInquiry.ReadCount);
            }
            await VerifyCommandStateAsync(provider, async db =>
            {
                Store saved = await db.Set<Store>().AsNoTracking().SingleAsync(ct);
                Assert.Equal((operation, customer), (saved.Id, saved.CustomerId));
                Assert.Single(await db.Set<StoreVendorBranch>().AsNoTracking().ToListAsync(ct));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
                Assert.Equal(2, receipts.Count);
                Assert.All(receipts, row =>
                {
                    Assert.Equal(operation, row.ResourceId);
                    Assert.NotNull(row.CompletedAtUtc);
                });
                Assert.Single(receipts, row => row.OperationName == "customers.consume-store-verification" && row.IdempotencyKey == verification.ToString("D"));
                Assert.Single(receipts, row => row.OperationName == "customers.create-my-store" && row.IdempotencyKey == operation.ToString("D"));
                Assert.Empty(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
            });
        }, services =>
        {
            services.AddSingleton(pricing).AddSingleton<IPricingCoverageApi>(pricing).AddSingleton<IMyStorePostalInquiryStore>(inquiry);
            ServiceDescriptor original = Assert.Single(services, item => item.ServiceType == typeof(IBusinessIdempotencyStore<CustomersWriteModule>));
            services.Remove(original);
            services.AddScoped<IBusinessIdempotencyStore<CustomersWriteModule>>(scope =>
                new Idem07FaultingStore((IBusinessIdempotencyStore<CustomersWriteModule>)ActivatorUtilities.CreateInstance(scope, original.ImplementationType!),
                    scope.GetRequiredService<CustomersDbContext>(), fault));
        });
    }

    private sealed class Idem07RegistrationFault(string phase)
    {
        public bool Fired { get; private set; }

        public void Interrupt(string point)
        {
            if (!Fired && point == phase)
            {
                Fired = true;
                throw new InvalidOperationException("fixture reservation interruption");
            }
        }
    }

    private sealed class Idem07FaultingStore(IBusinessIdempotencyStore<CustomersWriteModule> inner, CustomersDbContext db,
        Idem07RegistrationFault fault) : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        public Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
            inner.InspectBatchAsync(requests, cancellationToken);

        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            inner.InspectAsync(request, cancellationToken);

        public async Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            BusinessIdempotencyResult result = await inner.ReserveAsync(request, cancellationToken);
            if (result.Status == BusinessIdempotencyStatus.Reserved)
            {
                fault.Interrupt(request.Identity.OperationName);
            }
            return result;
        }

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            inner.Complete(reservation, resourceId, completedUtc, payload);

        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion)
        {
            Assert.Contains(db.ChangeTracker.Entries<Store>(), row => row.State == EntityState.Added);
            inner.CompleteVersioned(reservation, completion);
            fault.Interrupt("completion");
        }
    }

    [Fact]
    public Task Idem07_reversed_reservation_order_concurrent_requests_commit_one_effect()
    {
        var gate = new Idem07TransactionGate(2);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            CancellationToken token = timeout.Token;
            int attempts = 0;
            async Task<Result> Execute(string first, string second)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IdempotencyOperation<CustomersWriteModule> Operation(string key) =>
                    new("customers.fixture-07-reverse", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson("same-effect"));
                return await services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>().ExecuteAsync(
                    services.GetRequiredService<ICustomersUnitOfWork>(), inner =>
                        services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>().ExecuteAsync(
                            IdempotencyExecution<CustomersWriteModule>.Receipt(Operation(first), IdempotencyStorage.NoResponse()),
                            async (reservations, stageToken) =>
                            {
                                Interlocked.Increment(ref attempts);
                                Result secondary = await reservations.ReserveAdditionalAsync(Operation(second),
                                    IdempotencySecondaryCompletion.WithoutResponse(), stageToken);
                                if (secondary.IsFailure)
                                {
                                    return secondary;
                                }
                                db.Add(NewCustomer(Guid.NewGuid()));
                                db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                                return Result.Success();
                            }, inner), TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: token);
            }
            gate.Armed = true;
            Result[] outcomes = await Task.WhenAll(Execute("a", "b"), Execute("b", "a"));
            gate.Armed = false;
            Assert.Equal(2, gate.IndependentConnections);
            Assert.All(outcomes, outcome => Assert.True(outcome.IsSuccess, outcome.Error.Code));
            Assert.InRange(attempts, 1, 2);
            Assert.True((await Execute("a", "b")).IsSuccess);
            Assert.True((await Execute("b", "a")).IsSuccess);
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Single(await db.Set<Customer>().AsNoTracking().ToListAsync(token));
                Assert.Single(await db.Set<OutboxMessage>().AsNoTracking().ToListAsync(token));
                List<IdempotencyRecord> receipts = await db.Set<IdempotencyRecord>().AsNoTracking().OrderBy(row => row.IdempotencyKey).ToListAsync(token);
                Assert.Collection(receipts, row => Assert.Equal("a", row.IdempotencyKey), row => Assert.Equal("b", row.IdempotencyKey));
                Assert.All(receipts, row =>
                {
                    Assert.Equal(2, row.ResultVersion);
                    Assert.Null(row.ResourceId);
                    Assert.NotNull(row.CompletedAtUtc);
                });
                Assert.Single(receipts.Select(row => row.CompletedAtUtc).Distinct());
            });
        }, services => services.AddDbContext<CustomersDbContext>(options => options.AddInterceptors(gate)));
    }
}
