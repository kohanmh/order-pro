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
    private static readonly DateTime FixtureTime = new(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    private static readonly BusinessIdempotencyResult Reserved = new(BusinessIdempotencyStatus.Reserved);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Batch_inspection_restores_old_typed_versions_and_rejects_unknown_evidence()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "42") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyResponse<Summary> contract = new IdempotencyResponse<Summary>(4, Info<Summary>())
            .WithHistorical(3, Info<int>(), count => new Summary(count, []));
        IdempotencyExecution<CustomersWriteModule, Result<Summary>> operation =
            IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract));
        IdempotencyInspection<Result<Summary>> replay = Assert.Single(await executor.InspectBatchAsync([operation], Ct));
        Assert.Equal(42, replay.Result.Value.Count);
        Assert.Equal(IdempotencyInspectionStatus.Replay, replay.Status);
        Assert.Equal(1, store.BatchInspections);
        Assert.Equal(0, store.ScalarInspections);
        store.Next = store.Next with { ResultVersion = 99 };
        Assert.Equal(IdempotencyInspectionStatus.InvalidEvidence, Assert.Single(await executor.InspectBatchAsync([operation], Ct)).Status);
        Assert.Equal(0, store.ReserveCalls);
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Batch_inspection_keeps_business_reference_read_on_scalar_path()
    {
        var id = Guid.NewGuid();
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, id) { ResultVersion = 1 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int reads = 0;
        var storage = IdempotencyStorage.BusinessReference(Contract<Guid>(), value => value,
            (resourceId, _) =>
            {
                reads++;
                return Task.FromResult(Result.Success(resourceId));
            });
        IdempotencyExecution<CustomersWriteModule, Result<Guid>> operation = IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage);
        IdempotencyInspection<Result<Guid>> result = Assert.Single(await executor.InspectBatchAsync([operation], Ct));
        Assert.Equal(IdempotencyInspectionStatus.Replay, result.Status);
        Assert.Equal(id, result.Result.Value);
        Assert.Equal(1, reads);
        Assert.Equal(1, store.ScalarInspections);
        Assert.Equal(0, store.BatchInspections);
        Assert.Equal(0, store.ReserveCalls);
    }
    [Fact]
    public async Task Scalars_Guid_DTO_and_collection_replay_without_artificial_resource_IDs()
    {
        await RoundTrip(42);
        await RoundTrip(5_000_000_000L);
        await RoundTrip("confirmed");
        await RoundTrip(Guid.Parse("b107c1aa-dc58-4e16-b921-8f98182accee"));
        await RoundTrip(new Summary(2, ["one", "two"]));
        await RoundTrip(new List<Summary> { new(1, ["one"]), new(2, ["two", "three"]) });
    }

    [Fact]
    public async Task Void_completion_has_no_resource_or_serialized_payload_and_replays()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyOperation<CustomersWriteModule> request = Request();
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(request, IdempotencyStorage.NoResponse()), _ => Task.FromResult(Result.Success()), Ct)).IsSuccess);
        IdempotencyCompletion completion = Assert.Single(store.Completions);
        Assert.Equal(IdempotencyCompletion.NoResponseVersion, completion.ResultVersion);
        Assert.Null(completion.ResourceId);
        Assert.Null(completion.Payload);
        Assert.True((await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(request, IdempotencyStorage.NoResponse()), _ => throw new InvalidOperationException("Replay cannot execute."), Ct)).IsSuccess);
    }

    [Fact]
    public async Task Historical_typed_version_is_explicitly_upgraded_and_unknown_is_rejected()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "42") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyOperation<CustomersWriteModule> request = Request();
        IdempotencyResponse<Summary> contract = new IdempotencyResponse<Summary>(4, Info<Summary>()).WithHistorical(3, Info<int>(), count => new Summary(count, []));
        Result<Summary> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.Snapshot(contract)), _ => throw new InvalidOperationException("Replay cannot execute."), Ct);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value.Count);
        Assert.Empty(store.Completions);
        store.Next = store.Next with { ResultVersion = 77 };
        Assert.Equal(CustomerErrors.IdempotencyConflict, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.Snapshot(contract)), _ => throw new InvalidOperationException("Unknown version cannot execute."), Ct)).Error);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("\"not-an-integer\"")]
    public async Task Malformed_or_missing_completed_result_never_executes_again(string? payload)
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: payload) { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result<int> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<int>())), _ => throw new InvalidOperationException("Invalid receipt cannot execute."), Ct);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Empty_object_without_custom_validator_is_rejected()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "{}") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result<Summary> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<Summary>())), _ => throw new InvalidOperationException("Replay cannot execute."), Ct);
        Assert.True(result.IsFailure);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Empty(store.Completions);
    }
    [Fact]
    public async Task Schema_validation_rejects_incomplete_JSON_without_reexecuting()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "{\"Count\":2}") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyResponse<Summary> response = Contract<Summary>().WithValidation(value => value.Codes is not null && value.Codes.Length == value.Count);
        Result<Summary> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(response)), _ => throw new InvalidOperationException("Invalid schema cannot execute."), Ct);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Oversized_snapshot_and_stage_exception_do_not_complete()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<string>())),
            _ => Task.FromResult(Result.Success(new string('x', 2100))), Ct));
        Assert.Empty(store.Completions);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<int>())),
            _ => throw new InvalidOperationException("Fixture failure."), Ct));
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Independent_secondary_resource_and_void_evidence_complete_together()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var resource = Guid.NewGuid();
        Result<int> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<int>())), async (scope, ct) =>
        {
            Assert.True((await scope.ReserveAdditionalAsync(Request("secondary.resource"), IdempotencySecondaryCompletion.ForResource(resource), ct)).IsSuccess);
            Assert.True((await scope.ReserveAdditionalAsync(Request("secondary.void"), IdempotencySecondaryCompletion.WithoutResponse(), ct)).IsSuccess);
            return Result.Success(2);
        }, Ct);
        Assert.Equal(2, result.Value);
        Assert.Equal(3, store.Completions.Count);
        Assert.Null(store.Completions[0].ResourceId);
        Assert.Equal(resource, store.Completions[1].ResourceId);
        Assert.Equal(1, store.Completions[1].ResultVersion);
        Assert.Equal(2, store.Completions[2].ResultVersion);
    }

    [Fact]
    public void Entity_and_polymorphic_object_are_not_snapshot_contracts()
    {
        Assert.Throws<ArgumentException>(() => new IdempotencyResponse<object>(3, Info<object>()));
        Assert.Throws<ArgumentException>(() => new IdempotencyResponse<Customer>(3, Info<Customer>()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"Name\":\"\",\"Codes\":[],\"Nested\":{\"Id\":0},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Codes\":[],\"Nested\":{\"Id\":0},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Nested\":{\"Id\":0},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":null,\"Codes\":[],\"Nested\":{\"Id\":0},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[],\"Nested\":null,\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[],\"Nested\":{},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[],\"Nested\":{\"Id\":\"bad\"},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[1],\"Nested\":{\"Id\":0},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[null],\"Nested\":{\"Id\":0},\"Children\":[],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[],\"Nested\":{\"Id\":0},\"Children\":[null],\"Note\":null}")]
    [InlineData("{\"Count\":0,\"Name\":\"\",\"Codes\":[],\"Nested\":{\"Id\":0},\"Children\":[{}],\"Note\":null}")]
    [InlineData(" ")]
    public async Task Invalid_structural_snapshots_are_not_replaced(string payload) =>
        await AssertRejected(Contract<StrictSnapshot>(), payload);

    [Fact]
    public async Task Valid_defaults_nullable_members_optional_constructor_and_nested_collections_replay()
    {
        const string payload = "{\"Count\":0,\"Name\":\"\",\"Codes\":[],\"Nested\":{\"Id\":0},\"Children\":[{\"Id\":0}],\"Note\":null}";
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: payload) { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result<StrictSnapshot> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<StrictSnapshot>())), _ => throw new InvalidOperationException("Replay cannot execute."), Ct);
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Count);
        Assert.Equal("", result.Value.Name);
        Assert.Empty(result.Value.Codes);
        Assert.Null(result.Value.Note);
        Assert.False(result.Value.Enabled);
        Assert.Equal(0, Assert.Single(result.Value.Children).Id);
        await RoundTrip(0);
        await RoundTrip(false);
        await RoundTrip("");
        await RoundTrip(new List<Child>());
        await RoundTrip(new NullableElements([null, "ok"]));
    }

    [Fact]
    public async Task Historical_missing_fields_invalid_conversion_and_custom_validation_are_rejected()
    {
        IdempotencyResponse<StrictSnapshot> contract = new IdempotencyResponse<StrictSnapshot>(4, Info<StrictSnapshot>())
            .WithHistorical(3, Info<Child>(), child => new StrictSnapshot(child.Id, null!, [], child, [], null));
        await AssertRejected(contract, "{}", 3);
        await AssertRejected(contract, "{\"Id\":0}", 3);
        await AssertRejected(contract, "{}", 77);
        await AssertRejected(Contract<Child>().WithValidation(child => child.Id > 0), "{\"Id\":0}");
    }

    [Fact]
    public async Task Invalid_new_snapshot_never_completes_any_reservation()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<StrictSnapshot>())),
            _ => Task.FromResult(Result.Success(new StrictSnapshot(0, null!, [], new Child(0), [], null))), Ct));
        Assert.Empty(store.Completions);
        Assert.Same(Reserved, store.Next);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<Child>().WithValidation(child => child.Id > 0))),
            _ => Task.FromResult(Result.Success(new Child(0))), Ct));
        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Required_properties_and_explicit_optional_defaults_follow_the_declared_metadata()
    {
        await AssertRejected(Contract<RequiredProperties>(), "{\"Count\":0}");
        await AssertRejected(Contract<RequiredProperties>(), "{\"Name\":null,\"Count\":0}");
        await AssertRejected(Contract<RequiredProperties>(), "{\"Name\":\"\"}");
        await RoundTrip(new RequiredProperties { Name = "", Count = 0 });
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "{}") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        };
        options.MakeReadOnly();
        var contract = new IdempotencyResponse<OptionalName>(3, (JsonTypeInfo<OptionalName>)options.GetTypeInfo(typeof(OptionalName)));
        Result<OptionalName> valid = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract.WithValidation(value => value.Name == "default"))), _ => throw new InvalidOperationException("Replay cannot execute."), Ct);
        Assert.True(valid.IsSuccess);
        Assert.Equal("default", valid.Value.Name);
        store.Next = Reserved;
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract)),
            _ => Task.FromResult(Result.Success(new OptionalName(null!))), Ct));
        Assert.Empty(store.Completions);
    }

    internal sealed record OptionalName(string Name = "default");
    internal sealed class RequiredProperties
    {
        public required string Name { get; init; }
        public int Count { get; init; }
        public string? Note { get; init; }
    }
    [Fact]
    public async Task Source_generated_metadata_rejects_missing_required_constructor_data_and_accepts_defaults()
    {
        IdempotencyResponse<Child> contract = new(3, TypedSnapshotJsonContext.Default.Child);
        await AssertRejected(contract, "{}");
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "{\"Id\":0}") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        Result<Child> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract)), _ => throw new InvalidOperationException("Replay cannot execute."), Ct);
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Id);
    }
    private static async Task AssertRejected<T>(IdempotencyResponse<T> contract, string payload, int version = 3)
    {
        var original = new BusinessIdempotencyResult(BusinessIdempotencyStatus.Replay, Payload: payload) { ResultVersion = version };
        var store = new SnapshotStore { Next = original };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        int stages = 0;
        Result<T> result = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract)), _ =>
        {
            stages++;
            throw new InvalidOperationException("Invalid receipt cannot execute.");
        }, Ct);
        Assert.True(result.IsFailure);
        Assert.Equal(CustomerErrors.IdempotencyConflict, result.Error);
        Assert.Equal(0, stages);
        Assert.Empty(store.Completions);
        Assert.Same(original, store.Next);
        Assert.Equal(1, store.ReserveCalls);
    }

    internal sealed record Child(int Id);
    internal sealed record StrictSnapshot(int Count, string Name, string[] Codes, Child Nested, List<Child> Children, string? Note, bool Enabled = false);
    internal sealed record NullableElements(string?[] Items);
    private static async Task RoundTrip<T>(T expected)
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyOperation<CustomersWriteModule> request = Request();
        IdempotencyResponse<T> contract = Contract<T>();
        Result<T> first = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.Snapshot(contract)), _ => Task.FromResult(Result.Success(expected)), Ct);
        Assert.True(first.IsSuccess);
        IdempotencyCompletion completion = Assert.Single(store.Completions);
        Assert.Null(completion.ResourceId);
        Assert.Equal(3, completion.ResultVersion);
        store.Next = new(BusinessIdempotencyStatus.Replay, Payload: completion.Payload) { ResultVersion = completion.ResultVersion };
        Result<T> replay = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(request, IdempotencyStorage.Snapshot(contract)), _ => throw new InvalidOperationException("Replay cannot execute."), Ct);
        Assert.True(replay.IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(expected, Info<T>()), JsonSerializer.Serialize(replay.Value, Info<T>()));
        Assert.Single(store.Completions);
    }

    private static JsonTypeInfo<T> Info<T>() => (JsonTypeInfo<T>)JsonSerializerOptions.Default.GetTypeInfo(typeof(T));
    private static IdempotencyResponse<T> Contract<T>() => new(3, Info<T>());
    private static GenericBusinessIdempotency<CustomersWriteModule> NewExecutor(SnapshotStore store) => new(store, new CustomersIdempotencyPolicy(), new FixedClock());

    private sealed class FixedClock : OrderPro.BuildingBlocks.Application.Clock.IDateTimeProvider
    {
        public DateTime UtcNow => Now;
        public DateTime Now => TypedIdempotencyExecutorTests.FixtureTime;
    }
    private static IdempotencyOperation<CustomersWriteModule> Request(string operation = "customers.typed-fixture") =>
        new(operation, operation, BusinessIdempotencyFingerprint.UpgradeUntaggedJson("payload"));

    internal sealed record Summary(int Count, string[]? Codes);

    private sealed class SnapshotStore : IBusinessIdempotencyStore<CustomersWriteModule>
    {
        public BusinessIdempotencyResult Next { get; set; } = Reserved;
        public int ReserveCalls { get; private set; }
        public List<IdempotencyCompletion> Completions { get; } = [];
        public int BatchInspections { get; private set; }
        public int ScalarInspections { get; private set; }
        public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            ScalarInspections++;
            return Task.FromResult(Next);
        }
        public Task<IReadOnlyList<BusinessIdempotencyResult>> InspectBatchAsync(
            IReadOnlyList<BusinessIdempotencyRequest> requests, CancellationToken cancellationToken)
        {
            BatchInspections++;
            return Task.FromResult<IReadOnlyList<BusinessIdempotencyResult>>(Enumerable.Repeat(Next, requests.Count).ToArray());
        }
        public Task<BusinessIdempotencyResult> ReserveAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            ReserveCalls++;
            return Task.FromResult(Next);
        }
        public void Complete(BusinessIdempotencyResult reservation, Guid resourceId, DateTime completedUtc, string? payload = null) =>
            CompleteVersioned(reservation, IdempotencyCompletion.ForResource(resourceId, completedUtc, payload));
        public void CompleteVersioned(BusinessIdempotencyResult reservation, IdempotencyCompletion completion)
        {
            Completions.Add(completion);
            Next = new(BusinessIdempotencyStatus.Replay, completion.ResourceId, completion.Payload) { ResultVersion = completion.ResultVersion };
        }
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(TypedIdempotencyExecutorTests.Child))]
internal sealed partial class TypedSnapshotJsonContext : System.Text.Json.Serialization.JsonSerializerContext;
