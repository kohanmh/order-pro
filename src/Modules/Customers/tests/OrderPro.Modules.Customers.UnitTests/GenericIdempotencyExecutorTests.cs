using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class GenericIdempotencyExecutorTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Resource = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly string[] ExpectedSteps = ["reserve", "stage", "complete"];
    private static readonly BusinessIdempotencyResult Reserved = new(BusinessIdempotencyStatus.Reserved);
    private static readonly BusinessIdempotencyResult Replayed = new(BusinessIdempotencyStatus.Replay, Resource);

    [Fact]
    public void Prepare_keeps_scope_actor_evidence_and_both_fingerprint_versions()
    {
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(new Store());
        var actor = Guid.NewGuid();
        BusinessIdempotencyRequest request = executor.Prepare(CustomersIdempotencyPolicy.Mutation("customers.create-customer", " key ", [" name "], actor));
        Assert.Equal(new IdempotencyIdentity("customers.create-customer", "module", "key"), request.Identity);
        Assert.Equal(new IdempotencyIdentity("customers-mutation", "module", "key"), request.HistoricalIdentity);
        Assert.Null(request.HistoricalFingerprints);
        Assert.Equal(BusinessIdempotencyFingerprint.ComputeVersion2(actor, "name"), request.Fingerprint);
        Assert.Equal(BusinessIdempotencyFingerprint.Compute(actor, "name"), Assert.Single(request.CompatibleFingerprints!));
        Assert.False(executor.IsValidKey("   "));
        Assert.False(executor.IsValidKey(new string('x', 161)));
        Assert.True(executor.IsValidKey(new string('x', 160)));
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, executor.KeyRequired);
        Assert.Null(executor.Prepare(new IdempotencyOperation("customers.fixture", "new", BusinessIdempotencyFingerprint.ComputeVersion2("actor-bound"))).CompatibleFingerprints);
    }

    [Fact]
    public async Task Reserves_then_stages_then_completes_once_with_typed_result()
    {
        var store = new Store(Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result result = await executor.ExecuteForResourceAsync(Request(executor), _ =>
        {
            store.Steps.Add("stage");
            return Task.FromResult(IdempotencyMutation.Completed(Result.Success(Resource), Resource, Now));
        }, TestContext.Current.CancellationToken);
        Assert.Equal(Resource, Assert.IsType<Result<Guid>>(result).Value);
        Assert.Equal(ExpectedSteps, store.Steps);
        Assert.Same(Reserved, Assert.Single(store.Completed));
    }

    [Fact]
    public async Task Replay_never_stages_or_completes_and_can_emit_metric()
    {
        var store = new Store(Replayed);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int observed = 0;
        Result result = await executor.ExecuteForResourceAsync(Request(executor), _ => throw new InvalidOperationException("Replay cannot stage."),
            TestContext.Current.CancellationToken, () => observed++);
        Assert.Equal(Resource, Assert.IsType<Result<Guid>>(result).Value);
        Assert.Equal(1, observed);
        Assert.Equal("reserve", Assert.Single(store.Steps));
        Assert.Empty(store.Completed);
    }

    [Theory]
    [InlineData(BusinessIdempotencyStatus.Conflict)]
    [InlineData(BusinessIdempotencyStatus.Incomplete)]
    [InlineData(BusinessIdempotencyStatus.Available)]
    public async Task Other_reservation_states_fail_without_mutation(BusinessIdempotencyStatus status)
    {
        var store = new Store(new BusinessIdempotencyResult(status));
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result result = await executor.ExecuteAsync(Request(executor, "customers.adjust-credit"), _ => throw new InvalidOperationException("Invalid reservation cannot stage."), TestContext.Current.CancellationToken);
        Assert.Equal(CustomerErrors.CreditIdempotencyConflict, result.Error);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Failure_or_success_without_completion_evidence_never_completes()
    {
        var store = new Store(Reserved, Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result failed = await executor.ExecuteAsync(Request(executor), _ => Task.FromResult<IdempotencyMutation>(Result.Failure(CustomerErrors.IdempotencyConflict)), TestContext.Current.CancellationToken);
        Assert.True(failed.IsFailure);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(Request(executor), _ => Task.FromResult<IdempotencyMutation>(Result.Success()), TestContext.Current.CancellationToken));
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Additional_key_is_consumed_only_on_success_and_cannot_escape_scope()
    {
        var second = new BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved);
        var store = new Store(Reserved, second);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IIdempotencyReservationScope? captured = null;
        Result result = await executor.ExecuteWithReplayAsync(Request(executor), async (scope, ct) =>
        {
            captured = scope;
            Assert.True((await scope.ReserveAdditionalAsync(Request(executor, "customers.consume-store-verification"), ct)).IsSuccess);
            return IdempotencyMutation.Completed(Result.Success(), Resource, Now);
        }, (_, _) => throw new InvalidOperationException("Unexpected replay."), Result.Failure, TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        Assert.Equal(2, store.Completed.Count);
        Assert.Same(Reserved, store.Completed[0]);
        Assert.Same(second, store.Completed[1]);
        Assert.NotNull(captured);
        await Assert.ThrowsAsync<InvalidOperationException>(() => captured.ReserveAdditionalAsync(Request(executor), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Secondary_replay_fails_even_if_staging_callback_ignores_failure()
    {
        var store = new Store(Reserved, Replayed);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result result = await executor.ExecuteWithReplayAsync(Request(executor), async (scope, ct) =>
        {
            _ = await scope.ReserveAdditionalAsync(Request(executor, "customers.consume-store-verification"), ct);
            return IdempotencyMutation.Completed(Result.Success(), Resource, Now);
        }, (_, _) => throw new InvalidOperationException("Unexpected replay."), Result.Failure, TestContext.Current.CancellationToken);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Cancellation_before_completion_never_completes()
    {
        var store = new Store(Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.ExecuteAsync(Request(executor), async _ =>
        {
            await cts.CancelAsync();
            return IdempotencyMutation.Completed(Result.Success(), Resource, Now);
        }, cts.Token));
        Assert.Empty(store.Completed);
    }

    private static GenericBusinessIdempotency<CustomersWriteModule> NewExecutor(Store store) => new(store, new CustomersIdempotencyPolicy());
    private static BusinessIdempotencyRequest Request(GenericBusinessIdempotency<CustomersWriteModule> executor, string operation = "customers.fixture") =>
        executor.Prepare(new IdempotencyOperation(operation, operation, BusinessIdempotencyFingerprint.UpgradeUntaggedJson("payload")));

    private sealed class Store(params BusinessIdempotencyResult[] outcomes) : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        private readonly Queue<BusinessIdempotencyResult> queue = new(outcomes);
        public List<string> Steps { get; } = [];
        public List<BusinessIdempotencyResult> Completed { get; } = [];
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(Replayed);
        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Steps.Add("reserve");
            return Task.FromResult(queue.Dequeue());
        }
        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null)
        {
            Assert.Equal(Resource, resourceId);
            Assert.Equal(Now, completedUtc);
            Steps.Add("complete");
            Completed.Add(reservation);
        }
    }
}
