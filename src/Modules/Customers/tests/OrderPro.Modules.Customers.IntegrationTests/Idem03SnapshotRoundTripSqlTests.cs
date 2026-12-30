using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Idem03_snapshot_roundtrip_failure_rolls_back_primary_secondary_business_and_outbox_then_retry_replays() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var customerId = Guid.NewGuid();
            var options = new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
            options.Converters.Add(new Idem03ChangedIntegerConverter());
            options.MakeReadOnly();
            var invalid = new IdempotencyResponse<int>(4, (JsonTypeInfo<int>)options.GetTypeInfo(typeof(int)));
            var valid = new IdempotencyResponse<int>(4, (JsonTypeInfo<int>)JsonSerializerOptions.Default.GetTypeInfo(typeof(int)));
            int staged = 0;

            async Task<Result<int>> Execute(IdempotencyStorage<int> storage)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(customerId);
                IdempotencyOperation<CustomersWriteModule> operation = new("customers.fixture-result", "same", fingerprint);
                IdempotencyOperation<CustomersWriteModule> secondary = new("customers.fixture-result-secondary", "same", fingerprint);
                Result result = await tx.ExecuteAsync(uow, async token => await executor.ExecuteAsync(
                    IdempotencyExecution<CustomersWriteModule>.Typed(operation, storage), async (reservations, inner) =>
                    {
                        Interlocked.Increment(ref staged);
                        Assert.True((await reservations.ReserveAdditionalAsync(secondary, IdempotencySecondaryCompletion.ForResource(customerId), inner)).IsSuccess);
                        db.Add(NewCustomer(customerId));
                        db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                        return Result.Success(7);
                    }, token), TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct);
                return result.IsSuccess ? (Result<int>)result : Result.Failure<int>(result.Error);
            }

            await Assert.ThrowsAsync<InvalidOperationException>(() => Execute(IdempotencyStorage.Snapshot(invalid)));
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(0, await read.Set<IdempotencyRecord>().CountAsync(ct));
            Assert.Equal(0, await read.Set<Customer>().CountAsync(ct));
            Assert.Equal(0, await read.Set<OutboxMessage>().CountAsync(ct));

            var previous = IdempotencyStorage.Snapshot(valid);
            Result<int>[] concurrent = await Task.WhenAll(Execute(previous), Execute(previous));
            Assert.All(concurrent, result => Assert.Equal(7, result.Value));
            Assert.Equal(2, staged);
            Assert.Equal(customerId, (await read.Set<Customer>().AsNoTracking().SingleAsync(ct)).Id);
            Assert.Equal(1, await read.Set<OutboxMessage>().CountAsync(ct));
            List<IdempotencyRecord> receipts = await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(2, receipts.Count);
            IdempotencyRecord primary = Assert.Single(receipts, row => row.OperationName == "customers.fixture-result");
            IdempotencyRecord other = Assert.Single(receipts, row => row.OperationName == "customers.fixture-result-secondary");
            Assert.Equal((4, "7", (Guid?)null), (primary.ResultVersion, primary.Result, primary.ResourceId));
            Assert.Equal((1, (string?)null, (Guid?)customerId), (other.ResultVersion, other.Result, other.ResourceId));
            Assert.NotNull(primary.CompletedAtUtc);
            Assert.Equal(primary.CompletedAtUtc, other.CompletedAtUtc);
            var next = new IdempotencyResponse<int>(5, (JsonTypeInfo<int>)JsonSerializerOptions.Default.GetTypeInfo(typeof(int)));
            var invalidNext = new IdempotencyResponse<int>(5, (JsonTypeInfo<int>)options.GetTypeInfo(typeof(int)));
            Assert.Equal(7, (await Execute(IdempotencyStorage.Snapshot(next).WithHistorical(previous))).Value);
            Assert.Equal(CustomerErrors.IdempotencyConflict, (await Execute(IdempotencyStorage.Snapshot(invalidNext).WithHistorical(previous))).Error);
            IdempotencyRecord replayed = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(row => row.Id == primary.Id, ct);
            Assert.Equal((primary.ResultVersion, primary.Result, primary.CompletedAtUtc), (replayed.ResultVersion, replayed.Result, replayed.CompletedAtUtc));
            Assert.Equal(2, staged);
        });

    private sealed class Idem03ChangedIntegerConverter : JsonConverter<int>
    {
        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt32() + 1;

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
    }
}
