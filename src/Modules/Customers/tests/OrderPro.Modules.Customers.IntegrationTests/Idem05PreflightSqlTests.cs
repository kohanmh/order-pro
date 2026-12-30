using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Integrations.Ordering;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public Task Idem05_create_store_preparation_race_resolves_committed_primary_without_duplicate_effect(bool secondFails, bool differentPayload)
    {
        var gate = new PreparationGate(secondFails);
        var ordering = new GatedOrdering(gate);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var customerId = Guid.NewGuid();
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                db.Add(NewCustomer(customerId));
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }
            var command = new CreateStoreCommand(Guid.NewGuid(), customerId, "Race store", "RACE", "idem05-create");
            Task<Result<Guid>> first = SendCommandAsync(provider, command, ct);
            await gate.FirstEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Task<Result<Guid>> second = SendCommandAsync(provider, differentPayload ? command with { Name = "Different" } : command, ct);
            await gate.BothEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Result<Guid> winner;
            try
            {
                winner = await first;
            }
            finally
            {
                gate.ReleaseSecond.TrySetResult();
            }
            Result<Guid> competing = await second;
            Assert.True(winner.IsSuccess, winner.Error.Code);
            if (differentPayload)
            {
                Assert.Equal(CustomerErrors.IdempotencyConflict, competing.Error);
            }
            else
            {
                Assert.Equal(winner.Value, competing.Value);
            }
            Assert.Equal(2, gate.Calls);
            Assert.Equal(winner.Value, (await SendCommandAsync(provider, command, ct)).Value);
            Assert.Equal(2, gate.Calls);
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(winner.Value, (await read.Set<Store>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.Equal(winner.Value, (await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct)).ResourceId);
            Assert.Empty(await read.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddSingleton<IOrderingMethodsClient>(ordering));
    }

    [Fact]
    public Task Idem05_vendor_mapping_eligible_lookup_failure_replays_after_other_scope_commits()
    {
        var gate = new PreparationGate(true);
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var pricing = new GatedVendor(gate, new VendorBranchLookup(branch, "Branch", "B01", vendor, "Vendor"));
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid storeId, _) = await SeedCustomerAndStoresAsync(provider, ct);
            var command = new MapStoreVendorBranchCommand(storeId, vendor, branch, vendor, "idem05-map");
            Task<Result<Guid>> first = SendCommandAsync(provider, command, ct);
            await gate.FirstEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Task<Result<Guid>> second = SendCommandAsync(provider, command, ct);
            await gate.BothEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Result<Guid> original;
            try
            {
                original = await first;
            }
            finally
            {
                gate.ReleaseSecond.TrySetResult();
            }
            Assert.Equal(original.Value, (await second).Value);
            Assert.Equal(original.Value, (await SendCommandAsync(provider, command, ct)).Value);
            Assert.Equal(2, gate.Calls);
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(original.Value, (await read.Set<StoreVendorBranch>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.Equal(original.Value, (await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct)).ResourceId);
            Assert.Empty(await read.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddSingleton<IPricingClient>(pricing));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Idem05_registration_coverage_failure_rechecks_after_commit_with_current_authorization(bool revokeMembership)
    {
        var gate = new PreparationGate(true);
        var pricing = new GatedCoverage(gate);
        var inquiry = new StoreRegistrationSqlTests.TestMyStorePostalInquiryStore();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            var customerId = Guid.NewGuid();
            var actor = Guid.NewGuid();
            var otherCustomer = Guid.NewGuid();
            var otherActor = Guid.NewGuid();
            var verification = Guid.NewGuid();
            var command = new CreateMyStoreCommand(actor, customerId, Guid.NewGuid(), "Store race", "1234567890", null, null, null, verification);
            var verificationRecord = new MyStorePostalInquiryRecord(verification, customerId, actor, command.PostalCode, "Fixture", 35.5m, 51.5m, null, null, null, DateTime.UtcNow.AddMinutes(10));
            inquiry.Set(verificationRecord);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                db.AddRange(NewCustomer(customerId), NewCustomer(otherCustomer), CustomerMembership.Create(actor, customerId),
                    CustomerMembership.Create(actor, otherCustomer), CustomerMembership.Create(otherActor, customerId));
                await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
            }

            Task<Result<CreateMyStoreResponse>> first = SendCommandAsync(provider, command, ct);
            await gate.FirstEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Task<Result<CreateMyStoreResponse>> second = SendCommandAsync(provider, command, ct);
            await gate.BothEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Result<CreateMyStoreResponse> original;
            try
            {
                original = await first;
                Assert.True(original.IsSuccess, original.Error.Code);
                Assert.Null(await inquiry.GetAsync(verification, ct));
                if (revokeMembership)
                {
                    await using AsyncServiceScope scope = provider.CreateAsyncScope();
                    CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                    db.Remove(await db.Set<CustomerMembership>().SingleAsync(row => row.CustomerId == customerId && row.UserId == actor, ct));
                    await scope.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);
                }
            }
            finally
            {
                gate.ReleaseSecond.TrySetResult();
            }
            Result<CreateMyStoreResponse> competing = await second;
            if (revokeMembership)
            {
                Assert.Equal(StoreErrors.CustomerNotFound, competing.Error);
            }
            else
            {
                Assert.Equal(original.Value.StoreId, competing.Value.StoreId);
                Assert.Equal(original.Value.Coverage.ToArray(), competing.Value.Coverage.ToArray());
                inquiry.Set(verificationRecord with { ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1) });
                int reads = inquiry.ReadCount;
                Result<CreateMyStoreResponse> replay = await SendCommandAsync(provider, command, ct);
                Assert.Equal(original.Value.Coverage.ToArray(), replay.Value.Coverage.ToArray());
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await SendCommandAsync(provider, command with { CustomerId = otherCustomer }, ct)).Error);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await SendCommandAsync(provider, command with { UserId = otherActor }, ct)).Error);
                Assert.Equal(reads, inquiry.ReadCount);
            }
            Assert.Equal(2, gate.Calls);
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(original.Value.StoreId, (await read.Set<Store>().AsNoTracking().SingleAsync(ct)).Id);
            List<IdempotencyRecord> receipts = await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(2, receipts.Count);
            Assert.All(receipts, receipt => Assert.Equal(command.OperationId, receipt.ResourceId));
            Assert.Equal(verification.ToString("D"), Assert.Single(receipts, receipt => receipt.OperationName == "customers.consume-store-verification").IdempotencyKey);
            Assert.Equal(1, await read.Set<StoreVendorBranch>().CountAsync(ct));
            Assert.Empty(await read.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddSingleton<IPricingCoverageApi>(pricing).AddSingleton<IMyStorePostalInquiryStore>(inquiry));
    }

    [Fact]
    public Task Idem05_postrollback_recheck_observes_other_transaction_and_no_partial_primary_secondary_effects() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            IServiceProvider services = owner.ServiceProvider;
            CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
            IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
            ITransactionExecutor<ICustomersUnitOfWork> transactions = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
            var winner = Guid.NewGuid();
            var rejected = Guid.NewGuid();
            VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson("idem05-rollback");
            IdempotencyExecution<CustomersWriteModule, Result<Guid>> primary = IdempotencyExecution<CustomersWriteModule>.Resource(new IdempotencyOperation<CustomersWriteModule>("customers.fixture-recheck", "operation", fingerprint));
            IdempotencyExecution<CustomersWriteModule, Result> secondary = IdempotencyExecution<CustomersWriteModule>.Receipt(new IdempotencyOperation<CustomersWriteModule>("customers.fixture-recheck-secondary", "verification", fingerprint),
                IdempotencyStorage.ResourceReceipt(), winner);
            var plan = new IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>(secondary, _ => Task.FromResult(Result.Success()),
                result => result.Error == StoreErrors.ConcurrencyConflict ? IdempotencyRecheckMode.PrimaryAndSecondaryEvidence : IdempotencyRecheckMode.None);
            Result<Guid> final = await executor.ExecuteAsync(primary, plan, (_, _) => Task.FromResult(IdempotencyPreparation<int>.Ready(1)),
                async (_, reserve, token) =>
                {
                    Result rolledBack = await transactions.ExecuteAsync(uow, async inner => await reserve(async (context, stageToken) =>
                    {
                        Assert.True((await context.ReserveAdditionalAsync(secondary, stageToken)).IsSuccess);
                        db.Add(NewCustomer(rejected));
                        db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                        return Result.Failure<Guid>(StoreErrors.ConcurrencyConflict);
                    }, inner), TransactionIsolation.Serializable, cancellationToken: token);
                    Assert.True(rolledBack.IsFailure);
                    await using AsyncServiceScope independent = provider.CreateAsyncScope();
                    IServiceProvider other = independent.ServiceProvider;
                    CustomersDbContext otherDb = other.GetRequiredService<CustomersDbContext>();
                    Assert.Equal(0, await otherDb.Set<IdempotencyRecord>().CountAsync(token));
                    Assert.Equal(0, await otherDb.Set<Customer>().CountAsync(token));
                    Assert.Equal(0, await otherDb.Set<OutboxMessage>().CountAsync(token));
                    ITransactionExecutor<ICustomersUnitOfWork> otherTx = other.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                    Result committed = await otherTx.ExecuteAsync(other.GetRequiredService<ICustomersUnitOfWork>(), async inner =>
                        await other.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>().ExecuteAsync(primary, async (context, stageToken) =>
                        {
                            Assert.True((await context.ReserveAdditionalAsync(secondary, stageToken)).IsSuccess);
                            otherDb.Add(NewCustomer(winner));
                            otherDb.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                            return Result.Success(winner);
                        }, inner), TransactionIsolation.Serializable, cancellationToken: token);
                    Assert.True(committed.IsSuccess);
                    return Result.Failure<Guid>(rolledBack.Error);
                }, ct);
            Assert.Equal(winner, final.Value);
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(winner, (await read.Set<Customer>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.Equal(1, await read.Set<OutboxMessage>().CountAsync(ct));
            List<IdempotencyRecord> receipts = await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(2, receipts.Count);
            Assert.All(receipts, receipt => Assert.Equal(winner, receipt.ResourceId));
        });

    [Fact]
    public Task Idem05_update_store_losing_preparation_replays_original_success_after_rowversion_changes()
    {
        var gate = new PreparationGate(true);
        var ordering = new GatedOrdering(gate);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid storeId, _) = await SeedCustomerAndStoresAsync(provider, ct);
            string rowVersion;
            await using (AsyncServiceScope readScope = provider.CreateAsyncScope())
            {
                CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                rowVersion = Convert.ToBase64String((await read.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == storeId, ct)).RowVersion);
            }
            var command = new UpdateStoreCommand(storeId, true, rowVersion, "idem05-update", 2m, Name: "Updated by winner");
            Task<Result> first = SendCommandAsync(provider, command, ct);
            await gate.FirstEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Task<Result> second = SendCommandAsync(provider, command, ct);
            await gate.BothEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            Result winner;
            try
            {
                winner = await first;
            }
            finally
            {
                gate.ReleaseSecond.TrySetResult();
            }
            Assert.True(winner.IsSuccess);
            Assert.True((await second).IsSuccess);
            Assert.True((await SendCommandAsync(provider, command, ct)).IsSuccess);
            Assert.Equal(2, gate.Calls);
            await using AsyncServiceScope finalScope = provider.CreateAsyncScope();
            CustomersDbContext final = finalScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Store saved = await final.Set<Store>().AsNoTracking().SingleAsync(row => row.Id == storeId, ct);
            Assert.Equal(command.Name, saved.Name);
            Assert.NotEqual(rowVersion, Convert.ToBase64String(saved.RowVersion));
            Assert.Equal(storeId, (await final.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct)).ResourceId);
            Assert.Empty(await final.Set<OutboxMessage>().AsNoTracking().ToListAsync(ct));
        }, services => services.AddSingleton<IOrderingMethodsClient>(ordering));
    }
    private sealed class PreparationGate(bool secondFails)
    {
        private int calls;
        public int Calls => Volatile.Read(ref calls);
        public TaskCompletionSource FirstEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource BothEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseSecond { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<bool> WaitAsync(CancellationToken ct)
        {
            int call = Interlocked.Increment(ref calls);
            if (call == 1)
            {
                FirstEntered.TrySetResult();
                await BothEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
                return true;
            }
            if (call == 2)
            {
                BothEntered.TrySetResult();
                if (secondFails)
                {
                    await ReleaseSecond.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
                    return false;
                }
                return true;
            }
            throw new InvalidOperationException("Confirmed replay must not call external preparation.");
        }
    }

    private sealed class GatedOrdering(PreparationGate gate) : IOrderingMethodsClient
    {
        public async Task<OrderingMethodValidationResult> ValidateAsync(IReadOnlyCollection<Guid> paymentMethodIds, IReadOnlyCollection<Guid> deliveryMethodIds, CancellationToken cancellationToken = default)
        {
            bool available = await gate.WaitAsync(cancellationToken);
            return new(available, available, available);
        }
    }

    private sealed class GatedVendor(PreparationGate gate, VendorBranchLookup branch) : IPricingClient
    {
        public Task<IReadOnlyList<VendorResponse>> GetVendorsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async Task<IReadOnlyList<VendorBranchLookup>> GetVendorBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            await gate.WaitAsync(cancellationToken) ? [branch] : [];

        public Task<IReadOnlyList<ActiveVendorCatalogItem>> ListActiveVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class GatedCoverage(PreparationGate gate) : IPricingCoverageApi
    {
        private readonly PricingCoverageMatch match = new(Guid.NewGuid(), "Vendor", 1, Guid.NewGuid(), "Branch");

        public async Task<Result<IReadOnlyList<PricingCoverageMatch>>> MatchCoverageAsync(decimal longitude, decimal latitude, CancellationToken cancellationToken = default) =>
            await gate.WaitAsync(cancellationToken)
                ? Result.Success<IReadOnlyList<PricingCoverageMatch>>([match])
                : Result.Failure<IReadOnlyList<PricingCoverageMatch>>(Error.Problem("Coverage.Unavailable", "Fixture coverage unavailable"));
    }
}
