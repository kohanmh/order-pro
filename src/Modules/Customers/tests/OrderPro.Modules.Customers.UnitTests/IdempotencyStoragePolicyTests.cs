using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed partial class TypedIdempotencyExecutorTests
{
    [Theory]
    [InlineData(1999, true)]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    [InlineData(10000, false)]
    public async Task Storage_measures_final_serialized_payload(int length, bool accepted)
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        string value = new('x', length - 2);
        Assert.Equal(length, JsonSerializer.Serialize(value, Info<string>()).Length);
        Func<Task<Result<string>>> execute = () => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<string>())),
            _ => Task.FromResult(Result.Success(value)), Ct);
        if (!accepted)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(execute);
            Assert.Empty(store.Completions);
            return;
        }
        Assert.Equal(value, (await execute()).Value);
        Assert.Equal(JsonSerializer.Serialize(value, Info<string>()), Assert.Single(store.Completions).Payload);
        Assert.Equal(value, (await execute()).Value);
        Assert.Single(store.Completions);
    }

    [Theory]
    [InlineData("?????")]
    [InlineData("a\"b\\c\n")]
    [InlineData("??")]
    [InlineData(" trailing  ")]
    public async Task Lower_limit_counts_escaped_and_unicode_JSON_units(string value)
    {
        var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        options.MakeReadOnly();
        var info = (JsonTypeInfo<string>)options.GetTypeInfo(typeof(string));
        var contract = new IdempotencyResponse<string>(3, info);
        string serialized = JsonSerializer.Serialize(value, info);
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract, serialized.Length - 1)), _ => Task.FromResult(Result.Success(value)), Ct));
        Assert.Empty(store.Completions);
        Assert.Equal(value, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract, serialized.Length)),
            _ => Task.FromResult(Result.Success(value)), Ct)).Value);
        Assert.Equal(serialized, Assert.Single(store.Completions).Payload);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2001)]
    public void Invalid_operation_limit_is_rejected_before_reserve(int limit) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => IdempotencyStorage.Snapshot(Contract<string>(), limit));

    [Fact]
    public async Task Explicit_void_and_resource_policy_only_replay_matching_evidence()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyOperation<CustomersWriteModule> request = Request();
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(request, IdempotencyStorage.NoResponse()),
            _ => Task.FromResult(Result.Success()), Ct)).IsSuccess);
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(request, IdempotencyStorage.NoResponse()), _ => throw new InvalidOperationException(), Ct)).IsSuccess);
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(request, IdempotencyStorage.ResourceReceipt()), _ => throw new InvalidOperationException(), Ct)).IsFailure);
        store.Next = Reserved;
        var id = Guid.NewGuid();
        Assert.Equal(id, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.ResourceReference()),
            _ => Task.FromResult(Result.Success(id)), Ct)).Value);
        Assert.Equal(id, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.ResourceReference()), _ => throw new InvalidOperationException(), Ct)).Value);
        Assert.Equal(1, store.Completions[^1].ResultVersion);
        Assert.Null(store.Completions[^1].Payload);
        Assert.Equal(id, store.Completions[^1].ResourceId);
        store.Next = Reserved;
        Assert.Equal(27L, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.ResourceReference(Contract<long>())),
            _ => Task.FromResult(Result.Success(27L)), Ct)).Value);
        Assert.Null(store.Completions[^1].ResourceId);
        Assert.Equal("27", store.Completions[^1].Payload);
    }

    [Fact]
    public async Task Compact_lossless_projection_replays_large_response_and_historical_version()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var response = new IdempotencyResponse<LargeResponse>(4, Info<LargeResponse>());
        IdempotencyResponse<CompactResponse> snapshot = new IdempotencyResponse<CompactResponse>(4, Info<CompactResponse>())
            .WithHistorical(3, Info<int>(), n => new CompactResponse(n));
        var storage = IdempotencyStorage.CompactSnapshot(response, snapshot,
            original => new CompactResponse(original.Text.Length), compact => new LargeResponse(new string('x', compact.Length)),
            (a, b) => a == b);
        var original = new LargeResponse(new string('x', 5000));
        Assert.True(JsonSerializer.Serialize(original, Info<LargeResponse>()).Length > 2000);
        Result<LargeResponse> first = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage),
            _ => Task.FromResult(Result.Success(original)), Ct);
        Assert.Equal(original, first.Value);
        Assert.Equal("{\"Length\":5000}", Assert.Single(store.Completions).Payload);
        Assert.Equal(original, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct)).Value);
        store.Next = new(BusinessIdempotencyStatus.Replay, Payload: "5000") { ResultVersion = 3 };
        Assert.Equal(original, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct)).Value);
        store.Next = store.Next with { Payload = "{}", ResultVersion = 4 };
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct)).IsFailure);
        Assert.Single(store.Completions);
    }

    [Theory]
    [InlineData("projection")]
    [InlineData("invalid_projected")]
    [InlineData("oversized")]
    [InlineData("reconstruction")]
    [InlineData("invalid_reconstructed")]
    [InlineData("not_equivalent")]
    public async Task Compact_failure_never_stages_primary_or_secondary(string failure)
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var storage = IdempotencyStorage.CompactSnapshot(Contract<LargeResponse>(), Contract<LargeResponse>(),
            original => failure switch
            {
                "projection" => throw new InvalidOperationException(),
                "invalid_projected" => new LargeResponse(null!),
                "oversized" => original,
                _ => new LargeResponse("x")
            },
            snapshot => failure switch
            {
                "reconstruction" => throw new InvalidOperationException(),
                "invalid_reconstructed" => new LargeResponse(null!),
                "not_equivalent" => snapshot,
                _ => new LargeResponse(new string('x', 3000))
            }, (a, b) => a == b);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), async (scope, ct) =>
        {
            Assert.True((await scope.ReserveAdditionalAsync(Request("secondary"), IdempotencySecondaryCompletion.WithoutResponse(), ct)).IsSuccess);
            return Result.Success(new LargeResponse(new string('x', 3000)));
        }, Ct));
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Business_reference_requires_original_authorized_durable_outcome()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var value = new BusinessOutcome(Guid.NewGuid(), "original");
        BusinessOutcome? durable = value;
        var storage = IdempotencyStorage.BusinessReference(Contract<BusinessOutcome>(), response => response.Id,
            (id, _) => Task.FromResult(durable?.Id == id ? Result.Success(durable) : Result.Failure<BusinessOutcome>(CustomerErrors.IdempotencyConflict)));
        Assert.Equal(value, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage),
            _ => Task.FromResult(Result.Success(value)), Ct)).Value);
        Assert.Equal(value.Id, Assert.Single(store.Completions).ResourceId);
        Assert.Null(store.Completions[0].Payload);
        Assert.Equal(value, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct)).Value);
        durable = null;
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct)).IsFailure);
        Assert.Single(store.Completions);
    }

    [Fact]
    public async Task Storage_change_requires_disjoint_explicit_historical_policy()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Guid.NewGuid()) };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var snapshot = IdempotencyStorage.Snapshot(new IdempotencyResponse<Guid>(3, Info<Guid>()));
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), snapshot), _ => throw new InvalidOperationException(), Ct)).IsFailure);
        Assert.Equal(store.Next.ResourceId, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), snapshot.WithHistorical(IdempotencyStorage.ResourceReference())),
            _ => throw new InvalidOperationException(), Ct)).Value);
        Assert.Throws<ArgumentException>(() => snapshot.WithHistorical(snapshot));
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Current_contract_validation_is_applied_to_historical_strategy_results()
    {
        var id = Guid.NewGuid();
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, id) };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyResponse<Guid> contract = new IdempotencyResponse<Guid>(3, Info<Guid>()).WithValidation(value => value != id);
        IdempotencyStorage<Guid> storage = IdempotencyStorage.Snapshot(contract).WithHistorical(IdempotencyStorage.ResourceReference());
        Result<Guid> replay = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct);
        Assert.True(replay.IsFailure);
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Invalid_reconstructed_replay_does_not_run_mutation()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "1") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var storage = IdempotencyStorage.CompactSnapshot(Contract<LargeResponse>(), Contract<int>(),
            value => value.Text.Length, _ => new LargeResponse(null!), (a, b) => a == b);
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => throw new InvalidOperationException(), Ct)).IsFailure);
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Cancellation_before_completion_keeps_all_reservations_incomplete()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<int>())),
            async (scope, ct) =>
            {
                Assert.True((await scope.ReserveAdditionalAsync(Request("secondary"), ct)).IsSuccess);
                await cancellation.CancelAsync();
                return Result.Success(5);
            }, cancellation.Token));
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Typed_and_void_preflight_resolve_the_same_storage_contract_without_reservation()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Available) };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result<Child>> typed = IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<Child>()));
        Assert.False((await executor.InspectAsync(typed, Ct)).HasResult);
        store.Next = new(BusinessIdempotencyStatus.Replay, Payload: "{\"Id\":0}") { ResultVersion = 3 };
        IdempotencyInspection<Result<Child>> valid = await executor.InspectAsync(typed, Ct);
        Assert.Equal(IdempotencyInspectionStatus.Replay, valid.Status);
        Assert.Equal(0, valid.Result.Value.Id);
        store.Next = store.Next with { Payload = "{}" };
        Assert.Equal(IdempotencyInspectionStatus.InvalidEvidence, (await executor.InspectAsync(typed, Ct)).Status);
        store.Next = new(BusinessIdempotencyStatus.Incomplete) { InvalidEvidence = true };
        Assert.Equal(IdempotencyInspectionStatus.InvalidEvidence, (await executor.InspectAsync(typed, Ct)).Status);
        store.Next = new(BusinessIdempotencyStatus.Replay) { ResultVersion = 2 };
        IdempotencyExecution<CustomersWriteModule, Result> noResponse = IdempotencyExecution<CustomersWriteModule>.Receipt(Request(), IdempotencyStorage.NoResponse());
        IdempotencyInspection<Result> completed = await executor.InspectAsync(noResponse, Ct);
        Assert.Equal(IdempotencyInspectionStatus.Replay, completed.Status);
        Assert.True(completed.Result.IsSuccess);
        Assert.Equal(0, store.ReserveCalls);
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Invalid_key_is_rejected_before_any_database_access()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation = IdempotencyExecution<CustomersWriteModule>.Resource(Request() with { Key = " " });
        Result<Guid> result = await executor.ExecuteAsync(operation, _ => throw new InvalidOperationException(), Ct);
        Assert.Equal(CustomerErrors.IdempotencyKeyRequired, result.Error);
        Assert.Equal(0, store.ReserveCalls);
        Assert.Empty(store.Completions);
    }
    internal sealed record LargeResponse(string Text);
    internal sealed record CompactResponse(int Length);
    internal sealed record BusinessOutcome(Guid Id, string Outcome);
}
