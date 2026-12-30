using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Customers.Commands.Import;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class Perf04VendorBranchImportTests
{
    [Fact]
    public async Task Multiple_stores_use_one_bulk_key_read_and_preserve_ordered_staged_business_rules()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var storeA = Guid.NewGuid();
        var storeB = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var vendor = Guid.NewGuid();
        var otherVendor = Guid.NewGuid();
        var existingBranch = Guid.NewGuid();
        var newBranch = Guid.NewGuid();
        var conflictingBranch = Guid.NewGuid();
        var otherBranch = Guid.NewGuid();
        StoreVendorBranch existing = StoreVendorBranch.Create(storeA, vendor, existingBranch, vendor).Value;
        var inserts = new List<StoreVendorBranch>();
        var removes = new List<StoreVendorBranch>();
        using var session = new ImportSession();
        int bulkReads = 0, pricingCalls = 0;
        var items = new ImportStoreVendorBranchItem[]
        {
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "reject-vendor", storeA, vendor, conflictingBranch),
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "other-store", storeB, vendor, newBranch),
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "missing", missing, vendor, newBranch),
            new(existing.Id, ImportStoreVendorBranchActions.Archive, "archive", storeA, vendor, existingBranch),
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "replacement", storeA, vendor, newBranch),
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "duplicate-pair", storeA, vendor, newBranch),
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "other-vendor", storeA, otherVendor, otherBranch),
            new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "ownership", storeB, vendor, otherBranch)
        };
        IStoreCommandRepository repo = CreateVendorBranchAccessRequestTests.Stub<IStoreCommandRepository>.Create((method, args) =>
        {
            Assert.True(session.Locked);
            switch (method)
            {
                case nameof(IStoreCommandRepository.GetVendorBranchesByIdsAsync):
                case nameof(IStoreCommandRepository.GetVendorBranchesByPairsAsync):
                    return Task.FromResult<IReadOnlyList<StoreVendorBranch>>([existing]);
                case nameof(IStoreCommandRepository.GetExistingIdsAsync):
                    return Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { storeA, storeB });
                case nameof(IStoreCommandRepository.ListVendorKeysByStoreIdsAsync):
                    bulkReads++;
                    Assert.True(Assert.IsAssignableFrom<IReadOnlyCollection<Guid>>(args[0]).ToHashSet().SetEquals([storeA, storeB]));
                    Assert.Equal(ct, args[1]);
                    return Task.FromResult<IReadOnlyList<(Guid, Guid)>>([(storeA, vendor)]);
                case nameof(IStoreCommandRepository.InsertVendorBranch):
                    inserts.Add(Assert.IsType<StoreVendorBranch>(args[0]));
                    return null!;
                case nameof(IStoreCommandRepository.RemoveVendorBranch):
                    removes.Add(Assert.IsType<StoreVendorBranch>(args[0]));
                    return null!;
                default:
                    throw new InvalidOperationException(method);
            }
        });
        IPricingClient pricing = CreateVendorBranchAccessRequestTests.Stub<IPricingClient>.Create((method, args) =>
        {
            Assert.Equal(nameof(IPricingClient.GetVendorBranchesAsync), method);
            Assert.False(session.Locked);
            pricingCalls++;
            Assert.Equal(3, Assert.IsAssignableFrom<IReadOnlyCollection<Guid>>(args[0]).Count);
            return Task.FromResult<IReadOnlyList<VendorBranchLookup>>(
                [new(newBranch, "Branch", "A", vendor, "Vendor"), new(otherBranch, "Other", "B", otherVendor, "Vendor2"), new(conflictingBranch, "Conflict", "C", vendor, "Vendor")]);
        });
        ICustomersUnitOfWork uow = CreateVendorBranchAccessRequestTests.Stub<ICustomersUnitOfWork>.Create((method, _) => throw new InvalidOperationException(method));
        ITransactionExecutor<ICustomersUnitOfWork> transactions = CreateVendorBranchAccessRequestTests.Stub<ITransactionExecutor<ICustomersUnitOfWork>>.Create((method, args) =>
        {
            Assert.Equal(nameof(ITransactionExecutor<ICustomersUnitOfWork>.ExecuteAsync), method);
            Assert.Same(uow, args[0]);
            Assert.Equal(TransactionIsolation.Serializable, args[2]);
            Assert.True(Assert.IsType<bool>(args[3]));
            return Assert.IsType<Func<CancellationToken, Task<Result>>>(args[1])(ct);
        });
        var receipts = new FreshReceipts();
        var idempotency = new GenericBusinessIdempotency<CustomersWriteModule>(receipts, new CustomersIdempotencyPolicy(), new FixedClock());
        var handler = new ImportStoreVendorBranchesCommandHandler(repo, pricing, uow, transactions, idempotency, session);
        Result<ImportStoreVendorBranchesResult> result = await handler.Handle(new ImportStoreVendorBranchesCommand(items), ct);
        Assert.True(result.IsSuccess);
        Assert.Equal(1, bulkReads);
        Assert.Equal(1, pricingCalls);
        Assert.Equal(items.Select(x => x.Id), result.Value.Results.Select(x => x.Id));
        Assert.Equal(StoreErrors.VendorAlreadyHasBranch.Code, result.Value.Results[0].ErrorCode);
        Assert.True(result.Value.Results[1].Succeeded);
        Assert.Equal(StoreErrors.NotFound(missing).Code, result.Value.Results[2].ErrorCode);
        Assert.All(result.Value.Results.Skip(3).Take(4), x => Assert.True(x.Succeeded, x.ErrorCode));
        Assert.Equal(StoreErrors.VendorBranchMismatch.Code, result.Value.Results[7].ErrorCode);
        Assert.Equal(existing, Assert.Single(removes));
        Assert.Equal(3, inserts.Count);
        Assert.Contains(inserts, x => x.StoreId == storeB && x.VendorId == vendor);
        Assert.Contains(inserts, x => x.StoreId == storeA && x.VendorId == vendor);
        Assert.Contains(inserts, x => x.StoreId == storeA && x.VendorId == otherVendor);
    }

    private sealed class ImportSession : ICustomersBulkImportSession, IDisposable
    {
        public bool Locked { get; private set; }
        public IDisposable BeginChunk() => this;
        public Task AcquireWriteLockAsync(CancellationToken cancellationToken)
        {
            Locked = true;
            return Task.CompletedTask;
        }
        public void Dispose() => Locked = false;
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime Now => UtcNow;
        public DateTime UtcNow => new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);
    }

    // Only the fresh path is simulated here; receipt semantics are exercised on actual SQL.
    private sealed class FreshReceipts : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        private readonly Guid transactionId = Guid.NewGuid();
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Import must inspect as a batch.");
        public Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BusinessIdempotencyResult>>(requests.Select(_ => new BusinessIdempotencyResult(BusinessIdempotencyStatus.Available)).ToArray());
        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved));
        public Task<IReadOnlyList<BusinessIdempotencyResult?>> ReserveBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BusinessIdempotencyResult?>>(requests.Select(
                _ => new BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved)).ToArray());
        public Guid GetOwningTransactionId() => transactionId;
        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            throw new InvalidOperationException("Import uses versioned completion.");
        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion) =>
            Assert.Equal(IdempotencyCompletion.NoResponseVersion, completion.ResultVersion);
        public Task ReleaseFailedBatchItemAsync(BusinessIdempotencyResult reservation, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
