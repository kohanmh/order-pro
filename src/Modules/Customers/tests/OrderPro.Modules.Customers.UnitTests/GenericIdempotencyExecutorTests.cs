using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class GenericIdempotencyExecutorTests
{
    private static readonly DateTime FixtureTime = new(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Resource = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly string[] ExpectedSteps = ["reserve", "stage", "complete"];
    private static readonly BusinessIdempotencyResult Reserved = new(BusinessIdempotencyStatus.Reserved);
    private static readonly BusinessIdempotencyResult Replayed = new(BusinessIdempotencyStatus.Replay, Resource);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(200, 1)]
    [InlineData(500, 1)]
    [InlineData(501, 2)]
    [InlineData(1000, 2)]
    [InlineData(5000, 10)]
    public async Task Batch_inspection_keeps_order_and_physical_batch_boundaries(int size, int batches)
    {
        var store = new Store { Inspection = new(BusinessIdempotencyStatus.Available) };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result>[] operations = Enumerable.Range(0, size).Select(index =>
            IdempotencyExecution<CustomersWriteModule>.Receipt(Request() with { Key = $" key-{index} " }, IdempotencyStorage.NoResponse())).ToArray();
        IReadOnlyList<IdempotencyInspection<Result>> results = await executor.InspectBatchAsync(operations, Ct);
        Assert.Equal(size, results.Count);
        Assert.All(results, result => Assert.Equal(IdempotencyInspectionStatus.Available, result.Status));
        Assert.Equal(batches, store.Batches.Count);
        Assert.Equal(Enumerable.Range(0, size).Select(index => $"key-{index}"), store.Batches.SelectMany(batch => batch).Select(request => request.Identity.Key));
        Assert.All(store.Batches, batch => Assert.InRange(batch.Length, 1, 500));
        Assert.Equal(0, store.ScalarInspections);
        Assert.Empty(store.Steps);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Batch_inspection_matches_scalars_and_preserves_special_fallback_order()
    {
        var store = new Store
        {
            SelectInspection = request => request.Identity.Key switch
            {
                "replay" => new(BusinessIdempotencyStatus.Replay) { ResultVersion = 2 },
                "conflict" => new(BusinessIdempotencyStatus.Conflict),
                "incomplete" => new(BusinessIdempotencyStatus.Incomplete),
                "invalid" => new(BusinessIdempotencyStatus.Incomplete) { InvalidEvidence = true },
                _ => new(BusinessIdempotencyStatus.Available)
            }
        };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        static IdempotencyExecution<CustomersWriteModule, Result> Def(string key) =>
            IdempotencyExecution<CustomersWriteModule>.Receipt(Request() with { Key = key }, IdempotencyStorage.NoResponse());
        IdempotencyExecution<CustomersWriteModule, Result> historical = IdempotencyExecution<CustomersWriteModule>.Receipt(
            Request() with { Key = "legacy", HistoricalIdentity = new("legacy", "module", "legacy") }, IdempotencyStorage.NoResponse());
        IdempotencyExecution<CustomersWriteModule, Result>[] operations =
            [Def("replay"), Def("conflict"), Def(" "), Def("incomplete"), Def("invalid"), historical, Def("missing"), Def("replay")];
        IReadOnlyList<IdempotencyInspection<Result>> batch = await executor.InspectBatchAsync(operations, Ct);
        Assert.Equal(2, store.Batches.Count);
        Assert.Equal(1, store.ScalarInspections);
        Assert.Equal(6, store.Batches.Sum(x => x.Length));
        for (int i = 0; i < operations.Length; i++)
        {
            IdempotencyInspection<Result> scalar = await executor.InspectAsync(operations[i], Ct);
            Assert.Equal(scalar.Status, batch[i].Status);
            Assert.Equal(scalar.HasResult, batch[i].HasResult);
            if (scalar.HasResult)
            {
                Assert.Equal(scalar.Result.IsSuccess, batch[i].Result.IsSuccess);
                Assert.Equal(scalar.Result.Error, batch[i].Result.Error);
            }
        }
        Assert.Equal(IdempotencyInspectionStatus.InvalidEvidence, batch[4].Status);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Batch_inspection_honors_cancellation_before_and_between_chunks()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var store = new Store { Inspection = new(BusinessIdempotencyStatus.Available), AfterBatch = cts.Cancel };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result>[] operations = Enumerable.Range(0, 501).Select(index =>
            IdempotencyExecution<CustomersWriteModule>.Receipt(Request() with { Key = $"key-{index}" }, IdempotencyStorage.NoResponse())).ToArray();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.InspectBatchAsync(operations, cts.Token));
        Assert.Single(store.Batches);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.InspectBatchAsync(operations, cts.Token));
        Assert.Single(store.Batches);
    }
    [Fact]
    public async Task Preparation_keeps_scope_actor_evidence_and_both_fingerprint_versions()
    {
        var store = new Store();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var actor = Guid.NewGuid();
        await executor.InspectAsync(IdempotencyExecution<CustomersWriteModule>.Resource(new IdempotencyOperation<CustomersWriteModule>("customers.create-customer", " key ", BusinessIdempotencyFingerprint.UpgradeUntaggedJson(actor, "name"), new IdempotencyIdentity("customers-mutation", "module", "key"))), Ct);
        BusinessIdempotencyRequest request = Assert.IsType<BusinessIdempotencyRequest>(store.LastInspection);
        Assert.Equal(new IdempotencyIdentity("customers.create-customer", "module", "key"), request.Identity);
        Assert.Equal(new IdempotencyIdentity("customers-mutation", "module", "key"), request.HistoricalIdentity);
        Assert.Null(request.HistoricalFingerprints);
        Assert.Equal(BusinessIdempotencyFingerprint.ComputeVersion2(actor, "name"), request.Fingerprint);
        Assert.Equal(BusinessIdempotencyFingerprint.Compute(actor, "name"), Assert.Single(request.CompatibleFingerprints!));
        Assert.False(executor.ValidateKey("   ").IsSuccess);
        Assert.False(executor.ValidateKey(new string('x', 161)).IsSuccess);
        Assert.True(executor.ValidateKey(new string('x', 160)).IsSuccess);
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, executor.ValidateKey("").Error);
        await executor.InspectAsync(IdempotencyExecution<CustomersWriteModule>.Resource(new IdempotencyOperation<CustomersWriteModule>("customers.fixture", "new", BusinessIdempotencyFingerprint.ComputeVersion2("actor-bound"))), Ct);
        Assert.Null(store.LastInspection.CompatibleFingerprints);
    }

    [Fact]
    public async Task Reserves_then_stages_then_completes_once_with_typed_result()
    {
        var store = new Store(Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result<Guid> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Resource(Request()), _ =>
        {
            store.Steps.Add("stage");
            return Task.FromResult(Result.Success(Resource));
        }, Ct);
        Assert.Equal(Resource, result.Value);
        Assert.Equal(ExpectedSteps, store.Steps);
        Assert.Same(Reserved, Assert.Single(store.Completed));
    }

    [Fact]
    public async Task Replay_never_stages_or_completes_and_can_emit_metric()
    {
        var store = new Store(Replayed);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int observed = 0;
        Result<Guid> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Resource(Request(), () => observed++),
            _ => throw new InvalidOperationException("Replay cannot stage."), Ct);
        Assert.Equal(Resource, result.Value);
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
        Result result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(Request("customers.adjust-credit"), IdempotencyStorage.ResourceReceipt()),
            _ => throw new InvalidOperationException("Invalid reservation cannot stage."), Ct);
        Assert.Equal(CustomerErrors.CreditIdempotencyConflict, result.Error);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Failure_or_success_without_completion_evidence_never_completes()
    {
        var store = new Store(Reserved, Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result> execution = IdempotencyExecution<CustomersWriteModule>.Receipt(Request(), IdempotencyStorage.ResourceReceipt());
        Result failed = await executor.ExecuteAsync(execution, _ => Task.FromResult(Result.Failure(CustomerErrors.IdempotencyConflict)), Ct);
        Assert.True(failed.IsFailure);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(execution, _ => Task.FromResult(Result.Success()), Ct));
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Additional_key_is_consumed_only_on_success_and_cannot_escape_scope()
    {
        var second = new BusinessIdempotencyResult(BusinessIdempotencyStatus.Reserved);
        var store = new Store(Reserved, second);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IIdempotencyReservationScope<CustomersWriteModule>? captured = null;
        Result result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(Request(), IdempotencyStorage.ResourceReceipt(), Resource), async (scope, ct) =>
        {
            captured = scope;
            Assert.True((await scope.ReserveAdditionalAsync(Request("customers.consume-store-verification"), ct)).IsSuccess);
            return Result.Success();
        }, Ct);
        Assert.True(result.IsSuccess);
        Assert.Equal(2, store.Completed.Count);
        Assert.Same(Reserved, store.Completed[0]);
        Assert.Same(second, store.Completed[1]);
        Assert.NotNull(captured);
        await Assert.ThrowsAsync<InvalidOperationException>(() => captured.ReserveAdditionalAsync(Request(), Ct));
        Assert.Throws<InvalidOperationException>(() => captured.SetResourceReference(Resource));
        Assert.Throws<InvalidOperationException>(() => captured.SetCompletionTime(FixtureTime));
    }

    [Fact]
    public async Task Secondary_replay_fails_even_if_staging_callback_ignores_failure()
    {
        var store = new Store(Reserved, Replayed);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(Request(), IdempotencyStorage.ResourceReceipt(), Resource), async (scope, ct) =>
        {
            _ = await scope.ReserveAdditionalAsync(Request("customers.consume-store-verification"), ct);
            return Result.Success();
        }, Ct);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Cancellation_before_completion_never_completes()
    {
        var store = new Store(Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(Request(), IdempotencyStorage.ResourceReceipt(), Resource), async _ =>
        {
            await cts.CancelAsync();
            return Result.Success();
        }, cts.Token));
        Assert.Empty(store.Completed);
    }

    [Theory]
    [InlineData(BusinessIdempotencyStatus.Available, IdempotencyInspectionStatus.Available, false)]
    [InlineData(BusinessIdempotencyStatus.Conflict, IdempotencyInspectionStatus.Conflict, true)]
    [InlineData(BusinessIdempotencyStatus.Incomplete, IdempotencyInspectionStatus.Incomplete, true)]
    [InlineData(BusinessIdempotencyStatus.Replay, IdempotencyInspectionStatus.InvalidEvidence, true)]
    public async Task Inspection_distinguishes_outcomes_and_preserves_dependency_recheck(BusinessIdempotencyStatus status, IdempotencyInspectionStatus expected, bool hasResult)
    {
        var store = new Store { Inspection = new(status) };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyInspection<Result<Guid>> inspected = await executor.InspectAsync(IdempotencyExecution<CustomersWriteModule>.Resource(Request()), Ct);
        Assert.Equal(expected, inspected.Status);
        Assert.Equal(hasResult, inspected.HasResult);
        var original = Error.Problem("Dependency.Unavailable", "Unavailable");
        Assert.Equal(status is BusinessIdempotencyStatus.Conflict or BusinessIdempotencyStatus.Replay
            ? CustomerErrors.IdempotencyConflict : original, inspected.AfterFailure(original).Error);
        Assert.Empty(store.Steps);
    }

    [Fact]
    public async Task Business_reference_domain_history_and_authoritative_replay_share_one_definition()
    {
        var store = new Store(Replayed) { Inspection = new(BusinessIdempotencyStatus.Available) };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int reads = 0;
        IdempotencyExecution<CustomersWriteModule, Result> operation = IdempotencyExecution<CustomersWriteModule>.BusinessReference(Request(), Resource,
            (id, _) => { reads++; return Task.FromResult(Result.Success(id)); },
            _ => Task.FromResult<Result<Guid>?>(Result.Success(Resource)));
        IdempotencyInspection<Result> preflight = await executor.InspectAsync(operation, Ct);
        Assert.Equal(IdempotencyInspectionStatus.Replay, preflight.Status);
        Assert.Equal(Resource, Assert.IsType<Result<Guid>>(preflight.Result).Value);
        Assert.Equal(0, reads);
        Result result = await executor.ExecuteAsync(operation, _ => throw new InvalidOperationException("Replay cannot stage."), Ct);
        Assert.Equal(Resource, Assert.IsType<Result<Guid>>(result).Value);
        Assert.Equal(1, reads);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Undeclared_scope_context_is_rejected_before_inspection_or_reservation()
    {
        var store = new Store();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation = IdempotencyExecution<CustomersWriteModule>.Resource(
            Request() with { Context = new IdempotencyOperationContext(ScopeKey: "foreign") });
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.InspectAsync(operation, Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(operation, _ => throw new InvalidOperationException(), Ct));
        Assert.Null(store.LastInspection);
        Assert.Empty(store.Steps);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public async Task Invalid_key_never_inspects_reserves_or_prepares(string? input)
    {
        var store = new Store();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation = IdempotencyExecution<CustomersWriteModule>.Resource(Request() with { Key = input! });
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, (await executor.InspectAsync(operation, Ct)).Result.Error);
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, (await executor.ExecuteAsync(operation, _ => throw new InvalidOperationException(), Ct)).Error);
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, (await executor.ExecuteAsync<Result<Guid>, PreparedOperation>(
            operation, IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) => throw new InvalidOperationException(), (_, _, _) => throw new InvalidOperationException(), Ct)).Error);
        Assert.Null(store.LastInspection);
        Assert.Empty(store.Steps);
    }

    [Fact]
    public async Task Invalid_secondary_cannot_reserve_or_complete_even_if_ignored()
    {
        var store = new Store(Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result> execution = IdempotencyExecution<CustomersWriteModule>.Receipt(Request(), IdempotencyStorage.ResourceReceipt(), Resource);
        Result result = await executor.ExecuteAsync(execution, async (scope, ct) =>
        {
            Result failed = await scope.ReserveAdditionalAsync(Request() with { Key = new string('x', 161) }, ct);
            Assert.Equal(CustomerErrors.IdempotencyKeyRequired, failed.Error);
            return Result.Success();
        }, Ct);
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, result.Error);
        Assert.Equal("reserve", Assert.Single(store.Steps));
        Assert.Empty(store.Completed);
    }

    [Fact]
    public Task Oversized_technical_key_never_inspects_reserves_or_prepares() =>
        Invalid_key_never_inspects_reserves_or_prepares(new string('x', IdempotencyKey.MaxLength + 1));

    [Fact]
    public async Task Batch_reservation_preserves_order_and_bounds_physical_candidates()
    {
        var store = new Store(Enumerable.Repeat(Reserved, 501).ToArray());
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result>[] operations = Enumerable.Range(0, 502)
            .Select(index => IdempotencyExecution<CustomersWriteModule>.Receipt(
                Request() with { Key = index == 0 ? " " : $"fixture-{index}" },
                IdempotencyStorage.ResourceReceipt(), Resource)).ToArray();

        int observed = 0;
        await executor.ExecuteBatchAsync(operations, (index, _) =>
        {
            Assert.Equal(observed, index);
            return Task.FromResult(Result.Success());
        }, (index, outcome) =>
        {
            Assert.Equal(observed++, index);
            Assert.Equal(index != 0, outcome.Outcome.IsSuccess);
            Assert.Equal(index != 0, outcome.RequiresCommit);
        }, Ct);

        Assert.Equal(502, observed);
        Assert.Collection(store.ReservationBatchSizes, first => Assert.Equal(500, first), second => Assert.Equal(1, second));
        Assert.Equal(501, store.Completed.Count);
        Assert.DoesNotContain("reserve", store.Steps);
    }

    [Fact]
    public async Task Batch_reservation_rejects_a_changed_owning_transaction_before_completion()
    {
        var store = new Store(Reserved);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result> operation = IdempotencyExecution<CustomersWriteModule>.Receipt(
            Request(), IdempotencyStorage.ResourceReceipt(), Resource);
        store.AfterReservationBatch = () => store.TransactionId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteBatchAsync(
            [operation], (_, _) => throw new Xunit.Sdk.XunitException("Unexpected stage"),
            (_, _) => throw new Xunit.Sdk.XunitException("Unexpected result"), Ct));
        Assert.Empty(store.Completed);
    }

    private static GenericBusinessIdempotency<CustomersWriteModule> NewExecutor(Store store) => new(store, new CustomersIdempotencyPolicy(), new FixedClock());
    private static IdempotencyOperation<CustomersWriteModule> Request(string operation = "customers.fixture") =>
        new(operation, operation, BusinessIdempotencyFingerprint.UpgradeUntaggedJson("payload"));

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime Now => GenericIdempotencyExecutorTests.FixtureTime;
        public DateTime UtcNow => GenericIdempotencyExecutorTests.FixtureTime;
    }

    private sealed class Store(params BusinessIdempotencyResult[] outcomes) : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        private readonly Queue<BusinessIdempotencyResult> queue = new(outcomes);
        public List<string> Steps { get; } = [];
        public List<BusinessIdempotencyResult> Completed { get; } = [];
        public BusinessIdempotencyResult Inspection { get; set; } = Replayed;
        public List<BusinessIdempotencyRequest[]> Batches { get; } = [];
        public int ScalarInspections { get; private set; }
        public Func<BusinessIdempotencyRequest, BusinessIdempotencyResult>? SelectInspection { get; init; }
        public Action? AfterBatch { get; init; }
        public async Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Batches.Add(requests.ToArray());
            BusinessIdempotencyResult[] result = requests.Select(request => SelectInspection?.Invoke(request) ?? Inspection).ToArray();
            AfterBatch?.Invoke();
            return await Task.FromResult(result);
        }
        public BusinessIdempotencyRequest? LastInspection { get; private set; }
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            ScalarInspections++;
            LastInspection = request;
            return Task.FromResult(SelectInspection?.Invoke(request) ?? Inspection);
        }
        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Steps.Add("reserve");
            return Task.FromResult(queue.Dequeue());
        }
        public Guid TransactionId { get; set; } = Guid.NewGuid();
        public List<int> ReservationBatchSizes { get; } = [];
        public Action? AfterReservationBatch { get; set; }

        public Guid GetOwningTransactionId() => TransactionId;

        public Task<IReadOnlyList<BusinessIdempotencyResult?>> ReserveBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReservationBatchSizes.Add(requests.Count);
            BusinessIdempotencyResult?[] result = requests.Select(_ => queue.Dequeue()).ToArray();
            AfterReservationBatch?.Invoke();
            return Task.FromResult<IReadOnlyList<BusinessIdempotencyResult?>>(result);
        }

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null)
        {
            Assert.Equal(Resource, resourceId);
            Assert.Equal(FixtureTime, completedUtc);
            Steps.Add("complete");
            Completed.Add(reservation);
        }
    }
}
