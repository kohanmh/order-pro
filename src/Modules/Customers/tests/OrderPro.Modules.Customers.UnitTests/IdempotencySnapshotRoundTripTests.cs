using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed partial class TypedIdempotencyExecutorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Full_snapshot_must_be_readable_and_preserve_wire_result_before_completing_any_receipt(bool unreadable)
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var contract = new IdempotencyResponse<int>(3, ConverterInfo(new ChangedIntegerConverter(unreadable)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(
            IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract)), async (scope, ct) =>
            {
                Assert.True((await scope.ReserveAdditionalAsync(Request("secondary"), IdempotencySecondaryCompletion.WithoutResponse(), ct)).IsSuccess);
                return Result.Success(7);
            }, Ct));

        Assert.Empty(store.Completions);
        Assert.Same(Reserved, store.Next);
    }

    [Fact]
    public async Task Historical_upgrade_must_be_readable_by_the_current_contract()
    {
        IdempotencyResponse<int> contract = new IdempotencyResponse<int>(4, ConverterInfo(new ChangedIntegerConverter(false)))
            .WithHistorical(3, Info<int>(), value => value);
        await AssertRejected(contract, "7", 3);
    }

    [Fact]
    public async Task Full_snapshot_must_not_lose_a_read_only_wire_member()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);

        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(
            IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(Contract<ReadOnlySnapshot>())),
            _ => Task.FromResult(Result.Success(new ReadOnlySnapshot(8))), Ct));

        Assert.Empty(store.Completions);
    }

    [Fact]
    public async Task Explicit_equivalence_detects_semantic_loss_hidden_by_canonical_JSON()
    {
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyResponse<int> contract = new IdempotencyResponse<int>(4, ConverterInfo(new AbsoluteIntegerConverter()))
            .WithRoundTripEquivalence((original, restored) => original == restored)
            .WithHistorical(3, Info<int>(), value => value)
            .WithValidation(value => value != 0);

        var storage = IdempotencyStorage.Snapshot(contract);
        await Assert.ThrowsAsync<InvalidOperationException>(() => executor.ExecuteAsync(
            IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage), _ => Task.FromResult(Result.Success(-7)), Ct));
        Assert.Empty(store.Completions);
        Assert.Equal(7, (await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage),
            _ => Task.FromResult(Result.Success(7)), Ct)).Value);
        Assert.Equal("7", Assert.Single(store.Completions).Payload);
        Assert.Equal(4, store.Completions[0].ResultVersion);
        await AssertRejected(contract, "-7", 3);
    }

    [Fact]
    public async Task Historical_versions_accept_approved_old_wire_format_and_never_rewrite_it()
    {
        IdempotencyResponse<Child> contract = new IdempotencyResponse<Child>(5, TypedSnapshotJsonContext.Default.Child)
            .WithHistorical(3, Info<int>(), count => new Child(count))
            .WithHistorical(4, Info<Child>(), value => value);
        Assert.Throws<ArgumentOutOfRangeException>(() => contract.WithHistorical(3, Info<int>(), count => new Child(count)));
        Assert.Throws<ArgumentOutOfRangeException>(() => contract.WithHistorical(5, Info<Child>(), value => value));
        Assert.Throws<ArgumentOutOfRangeException>(() => contract.WithHistorical(2, Info<Child>(), value => value));
        var store = new SnapshotStore();
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        IdempotencyExecution<CustomersWriteModule, Result<Child>> definition =
            IdempotencyExecution<CustomersWriteModule>.Typed(Request(), IdempotencyStorage.Snapshot(contract));
        foreach ((int version, string payload) in new[] { (3, " 7 "), (4, "{ \"Id\":7,\"OldField\":true }"), (5, "{ \"Id\":7 }") })
        {
            var receipt = new BusinessIdempotencyResult(BusinessIdempotencyStatus.Replay, Payload: payload) { ResultVersion = version };
            store.Next = receipt;
            Assert.Equal(new Child(7), (await executor.ExecuteAsync(definition, _ => throw new InvalidOperationException(), Ct)).Value);
            Assert.Equal(IdempotencyInspectionStatus.Replay, (await executor.InspectAsync(definition, Ct)).Status);
            Assert.Same(receipt, store.Next);
            Assert.Empty(store.Completions);
        }
        await AssertRejected(contract, "7", 6);
        store.Next = Reserved;
        Assert.Equal(new Child(7), (await executor.ExecuteAsync(definition, _ => Task.FromResult(Result.Success(new Child(7))), Ct)).Value);
        IdempotencyCompletion completed = Assert.Single(store.Completions);
        Assert.Equal(5, completed.ResultVersion);
        Assert.Equal("{\"Id\":7}", completed.Payload);
    }

    [Fact]
    public async Task Historical_storage_strategy_cannot_bypass_current_wire_roundtrip()
    {
        var store = new SnapshotStore { Next = new(BusinessIdempotencyStatus.Replay, Payload: "7") { ResultVersion = 3 } };
        GenericBusinessIdempotency<CustomersWriteModule> executor = NewExecutor(store);
        var current = new IdempotencyResponse<int>(4, ConverterInfo(new ChangedIntegerConverter(false)));
        IdempotencyStorage<int> storage = IdempotencyStorage.Snapshot(current).WithHistorical(IdempotencyStorage.Snapshot(Contract<int>()));
        Result<int> rejected = await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(Request(), storage),
            _ => throw new InvalidOperationException("Historical receipt cannot execute again."), Ct);
        Assert.True(rejected.IsFailure);
        Assert.Empty(store.Completions);
        Assert.Equal(3, store.Next.ResultVersion);
        Assert.Equal("7", store.Next.Payload);
    }

    private sealed class AbsoluteIntegerConverter : JsonConverter<int>
    {
        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt32();

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(Math.Abs(value));
    }


    private static JsonTypeInfo<int> ConverterInfo(JsonConverter<int> converter)
    {
        var options = new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        options.Converters.Add(converter);
        options.MakeReadOnly();
        return (JsonTypeInfo<int>)options.GetTypeInfo(typeof(int));
    }

    private sealed class ChangedIntegerConverter(bool unreadable) : JsonConverter<int>
    {
        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            unreadable ? throw new JsonException("Invalid fixture value.") : reader.GetInt32() + 1;

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
    }

    internal sealed class ReadOnlySnapshot
    {
        public ReadOnlySnapshot() { }
        public ReadOnlySnapshot(int count) => Count = count;
        public int Count { get; }
    }
}
