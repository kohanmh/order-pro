using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class IdempotencyPreflightTests
{
    private static readonly Guid Resource = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly BusinessIdempotencyResult Available = new(BusinessIdempotencyStatus.Available);
    private static readonly BusinessIdempotencyResult Reserved = new(BusinessIdempotencyStatus.Reserved);
    private static readonly BusinessIdempotencyResult Replayed = new(BusinessIdempotencyStatus.Replay, Resource);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Available_preflight_prepares_once_outside_transaction_then_reserves_and_completes()
    {
        var store = new Store([Available], [Reserved]);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int prepareCalls = 0, mutationCalls = 0;
        Result<Guid> result = await executor.ExecuteAsync(ResourceOperation(), IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) =>
            {
                Assert.False(store.InTransaction);
                prepareCalls++;
                return Task.FromResult(IdempotencyPreparation<int>.Ready(42));
            },
            (data, reserve, ct) => WithinTransactionAsync(store, reserve, (_, _) =>
            {
                Assert.Equal(42, data);
                mutationCalls++;
                return Task.FromResult(Result.Success(Resource));
            }, ct), Ct);
        Assert.Equal(Resource, result.Value);
        Assert.Equal(1, prepareCalls);
        Assert.Equal(1, mutationCalls);
        Assert.Single(store.Inspected);
        Assert.Single(store.ReservedRequests);
        Assert.Equal(Resource, Assert.Single(store.Completed).ResourceId);
    }

    [Theory]
    [InlineData(BusinessIdempotencyStatus.Replay, true)]
    [InlineData(BusinessIdempotencyStatus.Conflict, false)]
    [InlineData(BusinessIdempotencyStatus.Incomplete, false)]
    public async Task Completed_or_rejected_preflight_skips_dependency_and_transaction(BusinessIdempotencyStatus status, bool success)
    {
        var store = new Store([new(status, status == BusinessIdempotencyStatus.Replay ? Resource : null)], []);
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) => throw new InvalidOperationException("Dependency must not execute."),
            (int _, IdempotencyReservedMutation<CustomersWriteModule, Result<Guid>> _, CancellationToken _) => throw new InvalidOperationException("Transaction must not execute."), Ct);
        Assert.Equal(success, result.IsSuccess);
        if (success)
        {
            Assert.Equal(Resource, result.Value);
        }
        else
        {
            Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        }
        Assert.Single(store.Inspected);
        Assert.Empty(store.ReservedRequests);
    }

    [Theory]
    [InlineData(BusinessIdempotencyStatus.Available)]
    [InlineData(BusinessIdempotencyStatus.Replay)]
    [InlineData(BusinessIdempotencyStatus.Conflict)]
    [InlineData(BusinessIdempotencyStatus.Incomplete)]
    public async Task Eligible_dependency_failure_is_rechecked_once_with_approved_outcome(BusinessIdempotencyStatus status)
    {
        var store = new Store([Available, new(status, status == BusinessIdempotencyStatus.Replay ? Resource : null)], []);
        int preparation = 0;
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) =>
            {
                preparation++;
                return Task.FromResult(IdempotencyPreparation<int>.RejectAndRecheck(CustomerErrors.OrderingMethodsUnavailable, IdempotencyRecheckMode.CommittedPrimary));
            }, (_, _, _) => throw new InvalidOperationException("No mutation after failure."), Ct);
        Assert.Equal(1, preparation);
        if (status == BusinessIdempotencyStatus.Replay)
        {
            Assert.Equal(Resource, result.Value);
        }
        else
        {
            Assert.Equal(status == BusinessIdempotencyStatus.Conflict ? CustomerErrors.IdempotencyConflict : CustomerErrors.OrderingMethodsUnavailable, result.Error);
        }
        Assert.Equal(2, store.Inspected.Count);
        Assert.Empty(store.ReservedRequests);
    }

    [Fact]
    public async Task Noneligible_failure_cancellation_and_unexpected_failure_are_not_rechecked()
    {
        var store = new Store([Available, Available, Available], []);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation = ResourceOperation();
        Result<Guid> result = await executor.ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) => Task.FromResult(IdempotencyPreparation<int>.Reject(StoreErrors.CustomerNotFound)),
            (_, _, _) => throw new InvalidOperationException(), Ct);
        Assert.Equal(StoreErrors.CustomerNotFound, result.Error);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) => throw new InvalidOperationException("Unexpected dependency."),
            (int _, IdempotencyReservedMutation<CustomersWriteModule, Result<Guid>> _, CancellationToken _) => throw new InvalidOperationException(), Ct));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            async (_, _) =>
            {
                await cts.CancelAsync();
                return IdempotencyPreparation<int>.Ready(1);
            }, (_, _, _) => throw new InvalidOperationException(), cts.Token));
        Assert.Equal(3, store.Inspected.Count);
        Assert.Empty(store.ReservedRequests);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Reservation_replay_after_preparation_never_mutates_or_completes_again()
    {
        var store = new Store([Available], [Replayed]);
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>.Primary,
            (_, _) => Task.FromResult(IdempotencyPreparation<int>.Ready(9)),
            (_, reserve, ct) => WithinTransactionAsync(store, reserve, (_, _) => throw new InvalidOperationException("Replay cannot mutate."), ct), Ct);
        Assert.Equal(Resource, result.Value);
        Assert.Single(store.Inspected);
        Assert.Single(store.ReservedRequests);
        Assert.Empty(store.Completed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Secondary_consumption_never_authorizes_an_unrelated_primary(bool matchingPrimary)
    {
        var store = new Store([Available, Replayed, matchingPrimary ? Replayed : Available], []);
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int authorization = 0;
        var plan = new IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>(SecondaryOperation(),
            _ => { authorization++; return Task.FromResult(Result.Success()); }, _ => IdempotencyRecheckMode.None);
        Result<Guid> result = await executor.ExecuteAsync(ResourceOperation(), plan,
            (_, _) => Task.FromResult(IdempotencyPreparation<int>.RejectAndRecheck(StoreErrors.InvalidVerificationId, IdempotencyRecheckMode.PrimaryAndSecondaryEvidence)),
            (_, _, _) => throw new InvalidOperationException(), Ct);
        Assert.Equal(1, authorization);
        Assert.Equal("secondary", store.Inspected[1].Identity.OperationName);
        if (matchingPrimary)
        {
            Assert.Equal(Resource, result.Value);
        }
        else
        {
            Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        }
        Assert.Empty(store.ReservedRequests);
    }

    [Fact]
    public async Task Recheck_preserves_authorization_even_when_matching_primary_has_completed()
    {
        var store = new Store([Available, Replayed], []);
        var plan = new IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>(SecondaryOperation(),
            _ => Task.FromResult(Result.Failure(StoreErrors.CustomerNotFound)), _ => IdempotencyRecheckMode.None);
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), plan,
            (_, _) => Task.FromResult(IdempotencyPreparation<int>.RejectAndRecheck(StoreErrors.VerificationMismatch, IdempotencyRecheckMode.PrimaryEvidence)),
            (_, _, _) => throw new InvalidOperationException(), Ct);
        Assert.Equal(StoreErrors.CustomerNotFound, result.Error);
        Assert.Equal(2, store.Inspected.Count);
        Assert.Empty(store.ReservedRequests);
    }

    [Fact]
    public async Task Postrollback_recheck_runs_after_owner_returns_and_never_reruns_mutation()
    {
        var store = new Store([Available, Replayed], [Reserved]);
        var plan = new IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>(SecondaryOperation(), _ => Task.FromResult(Result.Success()),
            result => result.Error == StoreErrors.ConcurrencyConflict ? IdempotencyRecheckMode.CommittedPrimary : IdempotencyRecheckMode.None);
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), plan,
            (_, _) => Task.FromResult(IdempotencyPreparation<int>.Ready(1)),
            (_, reserve, ct) => WithinTransactionAsync(store, reserve, (_, _) => Task.FromResult(Result.Failure<Guid>(StoreErrors.ConcurrencyConflict)), ct), Ct);
        Assert.Equal(Resource, result.Value);
        Assert.Equal(2, store.Inspected.Count);
        Assert.Single(store.ReservedRequests);
        Assert.Empty(store.Completed);
    }

    [Fact]
    public async Task Secondary_check_during_preparation_is_read_only_and_consumption_stops_execution()
    {
        var store = new Store([Available, Replayed, Available], []);
        var plan = new IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>(SecondaryOperation(), _ => Task.FromResult(Result.Success()),
            _ => IdempotencyRecheckMode.None);
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), plan, async (context, ct) =>
        {
            Result claimed = await context.CheckSecondaryAsync(ct);
            Assert.True(claimed.IsFailure);
            return IdempotencyPreparation<int>.RejectAndRecheck(claimed.Error, IdempotencyRecheckMode.PrimaryEvidence);
        }, (_, _, _) => throw new InvalidOperationException(), Ct);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Equal(3, store.Inspected.Count);
        Assert.Empty(store.ReservedRequests);
    }

    [Theory]
    [InlineData("{}", 3)]
    [InlineData("{\"Name\":\"valid\"}", 99)]
    public async Task Invalid_snapshot_or_unknown_version_stops_before_preparation(string payload, int version)
    {
        var store = new Store([new BusinessIdempotencyResult(BusinessIdempotencyStatus.Replay, Payload: payload) { ResultVersion = version }], []);
        var contract = new IdempotencyResponse<RequiredResponse>(3,
            (System.Text.Json.Serialization.Metadata.JsonTypeInfo<RequiredResponse>)System.Text.Json.JsonSerializerOptions.Default.GetTypeInfo(typeof(RequiredResponse)));
        IdempotencyExecution<CustomersWriteModule, Result<RequiredResponse>> operation = IdempotencyExecution<CustomersWriteModule>.Typed(Operation("snapshot"), IdempotencyStorage.Snapshot(contract));
        Result<RequiredResponse> result = await NewExecutor(store).ExecuteAsync(operation,
            IdempotencyPreflightPlan<CustomersWriteModule, Result<RequiredResponse>>.Primary,
            (_, _) => throw new InvalidOperationException("Invalid snapshot must not prepare."),
            (int _, IdempotencyReservedMutation<CustomersWriteModule, Result<RequiredResponse>> _, CancellationToken _) => throw new InvalidOperationException(), Ct);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Single(store.Inspected);
        Assert.Empty(store.ReservedRequests);
    }

    [Fact]
    public async Task Available_secondary_is_checked_once_and_preparation_context_cannot_escape()
    {
        var store = new Store([Available, Available], [Reserved]);
        var plan = new IdempotencyPreflightPlan<CustomersWriteModule, Result<Guid>>(SecondaryOperation(), _ => Task.FromResult(Result.Success()),
            _ => IdempotencyRecheckMode.None);
        IdempotencyPreparationContext? captured = null;
        Result<Guid> result = await NewExecutor(store).ExecuteAsync(ResourceOperation(), plan, async (context, ct) =>
        {
            captured = context;
            Assert.True((await context.CheckSecondaryAsync(ct)).IsSuccess);
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.CheckSecondaryAsync(ct));
            return IdempotencyPreparation<int>.Ready(1);
        }, (_, reserve, ct) => WithinTransactionAsync(store, reserve, (_, _) => Task.FromResult(Result.Success(Resource)), ct), Ct);
        Assert.True(result.IsSuccess);
        Assert.NotNull(captured);
        await Assert.ThrowsAsync<InvalidOperationException>(() => captured.CheckSecondaryAsync(Ct));
        Assert.Equal(2, store.Inspected.Count);
        Assert.Single(store.ReservedRequests);
    }

    [Fact]
    public async Task Declared_target_mismatch_is_invalid_evidence_not_a_successful_void_replay()
    {
        var store = new Store([Replayed], []);
        IdempotencyExecution<CustomersWriteModule, Result> operation = IdempotencyExecution<CustomersWriteModule>.Receipt(Operation("target"), IdempotencyStorage.ResourceReceipt(), Guid.NewGuid());
        Result result = await NewExecutor(store).ExecuteAsync(operation, IdempotencyPreflightPlan<CustomersWriteModule, Result>.Primary,
            (_, _) => throw new InvalidOperationException("Mismatched target must not prepare."),
            (int _, IdempotencyReservedMutation<CustomersWriteModule, Result> _, CancellationToken _) => throw new InvalidOperationException(), Ct);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Empty(store.ReservedRequests);
    }

    internal sealed record RequiredResponse(string Name);
    private static async Task<TResult> WithinTransactionAsync<TResult>(Store store, IdempotencyReservedMutation<CustomersWriteModule, TResult> reserve,
        Func<IIdempotencyReservationScope<CustomersWriteModule>, CancellationToken, Task<TResult>> stage, CancellationToken ct) where TResult : Result
    {
        store.InTransaction = true;
        try
        {
            return await reserve(stage, ct);
        }
        finally
        {
            store.InTransaction = false;
        }
    }

    private static IdempotencyExecution<CustomersWriteModule, Result<Guid>> ResourceOperation() =>
        IdempotencyExecution<CustomersWriteModule>.Resource(Operation("primary"));

    private static IdempotencyExecution<CustomersWriteModule, Result> SecondaryOperation() =>
        IdempotencyExecution<CustomersWriteModule>.Receipt(Operation("secondary"), IdempotencyStorage.ResourceReceipt(), Resource);

    private static IdempotencyOperation<CustomersWriteModule> Operation(string name) =>
        new(name, name, BusinessIdempotencyFingerprint.UpgradeUntaggedJson("fixture"));

    private static GenericBusinessIdempotency<CustomersWriteModule> NewExecutor(Store store) => new(store, new CustomersIdempotencyPolicy(), new Clock());

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime UtcNow => new(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class Store(BusinessIdempotencyResult[] inspections, BusinessIdempotencyResult[] reservations) : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        private readonly Queue<BusinessIdempotencyResult> inspectionQueue = new(inspections);
        private readonly Queue<BusinessIdempotencyResult> reservationQueue = new(reservations);
        public bool InTransaction { get; set; }
        public List<BusinessIdempotencyRequest> Inspected { get; } = [];
        public List<BusinessIdempotencyRequest> ReservedRequests { get; } = [];
        public List<IdempotencyCompletion> Completed { get; } = [];

        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Assert.False(InTransaction);
            Inspected.Add(request);
            return Task.FromResult(inspectionQueue.Dequeue());
        }

        public Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.False(InTransaction);
            Inspected.AddRange(requests);
            return Task.FromResult<IReadOnlyList<BusinessIdempotencyResult>>(Enumerable.Range(0, requests.Count)
                .Select(_ => inspectionQueue.Dequeue()).ToArray());
        }

        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            Assert.True(InTransaction);
            ReservedRequests.Add(request);
            return Task.FromResult(reservationQueue.Dequeue());
        }

        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            throw new InvalidOperationException("Versioned only.");

        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion)
        {
            Assert.True(InTransaction);
            Completed.Add(completion);
        }
    }
}
