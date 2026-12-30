using System.Text.Json;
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
    public Task Idem02_storage_boundaries_compact_concurrency_and_atomic_rollback() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            var contract = new IdempotencyResponse<string>(3, (JsonTypeInfo<string>)JsonSerializerOptions.Default.GetTypeInfo(typeof(string)));
            var compactContract = new IdempotencyResponse<int>(4, (JsonTypeInfo<int>)JsonSerializerOptions.Default.GetTypeInfo(typeof(int)));
            var full = IdempotencyStorage.Snapshot(contract);
            var compact = IdempotencyStorage.CompactSnapshot(contract, compactContract,
                value => value.Length, count => new string('x', count), (a, b) => a == b);
            int stages = 0;
            var timestamp = new DateTime(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);
            async Task<Result<string>> Execute(string key, string value, IdempotencyStorage<string> storage)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                IdempotencyOperation<CustomersWriteModule> primary = new("customers.fixture-storage", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(value));
                IdempotencyOperation<CustomersWriteModule> secondary = new("customers.fixture-storage-secondary", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(value));
                Result result = await tx.ExecuteAsync(uow, async token => await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(primary, storage), async (reservations, inner) =>
                {
                    Interlocked.Increment(ref stages);
                    var resource = Guid.NewGuid();
                    Assert.True((await reservations.ReserveAdditionalAsync(secondary, IdempotencySecondaryCompletion.ForResource(resource), inner)).IsSuccess);
                    db.Add(NewCustomer(resource));
                    db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = timestamp });
                    reservations.SetCompletionTime(timestamp);
                    return Result.Success(value);
                }, token), TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct);
                return result.IsSuccess ? (Result<string>)result : Result.Failure<string>(result.Error);
            }

            string maximum = new('x', 1998);
            Assert.Equal(maximum, (await Execute("maximum", maximum, full)).Value);
            Assert.Equal(maximum, (await Execute("maximum", maximum, full)).Value);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Execute("oversize", new string('x', 1999), full));
            string large = new('x', 10000);
            Result<string>[] results = await Task.WhenAll(Execute("compact", large, compact), Execute("compact", large, compact));
            Assert.All(results, result => Assert.Equal(large, result.Value));
            Assert.Equal(3, stages);

            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.False(read.Database.HasPendingModelChanges());
            List<IdempotencyRecord> receipts = await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(4, receipts.Count);
            IdempotencyRecord max = Assert.Single(receipts, row => row.OperationName == "customers.fixture-storage" && row.IdempotencyKey == "maximum");
            Assert.Equal(3, max.ResultVersion);
            Assert.Equal(JsonSerializer.Serialize(maximum), max.Result);
            Assert.Equal(2000, max.Result!.Length);
            Assert.Null(max.ResourceId);
            IdempotencyRecord compactReceipt = Assert.Single(receipts, row => row.OperationName == "customers.fixture-storage" && row.IdempotencyKey == "compact");
            Assert.Equal(4, compactReceipt.ResultVersion);
            Assert.Equal("10000", compactReceipt.Result);
            Assert.Null(compactReceipt.ResourceId);
            Assert.All(receipts, row => Assert.Equal(timestamp, row.CompletedAtUtc));
            Assert.DoesNotContain(receipts, row => row.IdempotencyKey == "oversize");
            Assert.Equal(2, await read.Set<Customer>().CountAsync(ct));
            Assert.Equal(2, await read.Set<OutboxMessage>().CountAsync(ct));
            foreach (IdempotencyRecord secondary in receipts.Where(row => row.OperationName == "customers.fixture-storage-secondary"))
            {
                Assert.Equal(1, secondary.ResultVersion);
                Assert.Null(secondary.Result);
                Assert.True(await read.Set<Customer>().AnyAsync(customer => customer.Id == secondary.ResourceId, ct));
            }
        });
}
