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
    public Task Idem01_typed_snapshot_concurrent_replay_without_resource_and_invalid_receipts_never_repeat_work() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            Guid firstId = Guid.NewGuid(), secondId = Guid.NewGuid();
            IdempotencyResponse<Idem01Summary> contract = new IdempotencyResponse<Idem01Summary>(4, (JsonTypeInfo<Idem01Summary>)JsonSerializerOptions.Default.GetTypeInfo(typeof(Idem01Summary)))
                .WithHistorical(3, (JsonTypeInfo<Idem01HistoricalSummary>)JsonSerializerOptions.Default.GetTypeInfo(typeof(Idem01HistoricalSummary)), old => new Idem01Summary(old.Count, old.Codes, old.Count == -2 ? null! : new Idem01Nested(old.Count)))
                .WithValidation(summary => summary.Count >= 0);
            int stages = 0;
            async Task<Result<Idem01Summary>> Execute(string payload, bool invalid = false)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                IdempotencyOperation<CustomersWriteModule> operation = new("customers.fixture-typed", invalid ? "invalid-new" : "typed", BusinessIdempotencyFingerprint.UpgradeUntaggedJson(payload));
                Result result = await tx.ExecuteAsync(uow, async token => await executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Typed(operation, IdempotencyStorage.Snapshot(contract)), _ =>
                {
                    Interlocked.Increment(ref stages);
                    db.AddRange(NewCustomer(invalid ? Guid.NewGuid() : firstId), NewCustomer(invalid ? Guid.NewGuid() : secondId));
                    db.Add(new OutboxMessage { Id = Guid.NewGuid(), Type = "fixture", Content = "{}", OccurredOnUtc = DateTime.UtcNow });
                    return Task.FromResult(Result.Success(new Idem01Summary(2, ["one", "two"], invalid ? null! : new Idem01Nested(2))));
                }, token), TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct);
                return result.IsSuccess ? (Result<Idem01Summary>)result : Result.Failure<Idem01Summary>(result.Error);
            }

            Result<Idem01Summary>[] concurrent = await Task.WhenAll(Execute("same"), Execute("same"));
            Assert.All(concurrent, result =>
            {
                Assert.True(result.IsSuccess, result.Error.Code);
                Assert.Equal(2, result.Value.Count);
                Assert.Equal(2, result.Value.Codes.Length);
            });
            Assert.Equal(1, stages);
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.False(read.Database.HasPendingModelChanges());
            IdempotencyRecord receipt = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
            Assert.Null(receipt.ResourceId);
            Assert.Equal(4, receipt.ResultVersion);
            Assert.NotNull(receipt.Result);
            Assert.NotNull(receipt.CompletedAtUtc);
            Assert.Equal(2, await read.Set<Customer>().CountAsync(ct));
            Assert.Equal(1, await read.Set<OutboxMessage>().CountAsync(ct));
            Assert.Equal(CustomerErrors.IdempotencyConflict, (await Execute("different")).Error);
            const string validHistory = "{\"Count\":2,\"Codes\":[\"one\",\"two\"]}";
            await read.Database.ExecuteSqlInterpolatedAsync($"UPDATE customers.IdempotencyRecords SET ResultVersion=3,Result={validHistory} WHERE Id={receipt.Id}", ct);
            Result<Idem01Summary> historical = await Execute("same");
            Assert.True(historical.IsSuccess);
            Assert.Equal(2, historical.Value.Nested.Count);
            Assert.Equal(1, stages);
            foreach ((int version, string? snapshot) in new (int, string?)[]
            {
                (4, "{}"), (4, "{\"Codes\":[],\"Nested\":{\"Count\":0}}"),
                (4, "{\"Count\":0,\"Codes\":null,\"Nested\":{\"Count\":0}}"),
                (4, "{\"Count\":0,\"Codes\":[],\"Nested\":{}}"),
                (4, "{\"Count\":0,\"Nested\":{\"Count\":0}}"),
                (4, "{\"Count\":1,\"Codes\":[null],\"Nested\":{\"Count\":1}}"),
                (4, "{\"Count\":-1,\"Codes\":[],\"Nested\":{\"Count\":0}}"),
                (3, "{\"Count\":-2,\"Codes\":[]}"),
                (3, "{}"), (77, receipt.Result), (4, "{"), (4, null)
            })
            {
                await read.Database.ExecuteSqlInterpolatedAsync($"UPDATE customers.IdempotencyRecords SET ResultVersion={version},Result={snapshot} WHERE Id={receipt.Id}", ct);
                Assert.Equal(CustomerErrors.IdempotencyConflict, (await Execute("same")).Error);
                IdempotencyRecord unchanged = await read.Set<IdempotencyRecord>().AsNoTracking().SingleAsync(ct);
                Assert.Equal(receipt.Id, unchanged.Id);
                Assert.Equal(receipt.CompletedAtUtc, unchanged.CompletedAtUtc);
                Assert.Equal(version, unchanged.ResultVersion);
                Assert.Equal(snapshot, unchanged.Result);
                Assert.Equal(1, stages);
                Assert.Equal(2, await read.Set<Customer>().CountAsync(ct));
                Assert.Equal(1, await read.Set<OutboxMessage>().CountAsync(ct));
            }
            await Assert.ThrowsAsync<InvalidOperationException>(() => Execute("new", invalid: true));
            Assert.Equal(2, stages);
            Assert.Equal(1, await read.Set<IdempotencyRecord>().CountAsync(ct));
            Assert.Equal(2, await read.Set<Customer>().CountAsync(ct));
            Assert.Equal(1, await read.Set<OutboxMessage>().CountAsync(ct));
        });

    [Fact]
    public Task Idem01_void_and_independent_secondary_completion_roll_back_together_on_failed_staging() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            Guid committedResource = Guid.NewGuid(), rejectedResource = Guid.NewGuid();
            async Task<Result> Execute(string key, Guid resource, bool fail)
            {
                await using AsyncServiceScope scope = provider.CreateAsyncScope();
                IServiceProvider services = scope.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                IdempotencyOperation<CustomersWriteModule> primary = new("customers.fixture-void", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(resource));
                IdempotencyOperation<CustomersWriteModule> secondary = new("customers.fixture-secondary", key, BusinessIdempotencyFingerprint.UpgradeUntaggedJson(resource));
                return await tx.ExecuteAsync(uow, token => executor.ExecuteAsync(IdempotencyExecution<CustomersWriteModule>.Receipt(primary, IdempotencyStorage.NoResponse()), async (reservations, inner) =>
                {
                    Result acquired = await reservations.ReserveAdditionalAsync(secondary, IdempotencySecondaryCompletion.ForResource(resource), inner);
                    if (acquired.IsFailure) { return acquired; }
                    db.Add(NewCustomer(resource));
                    return fail ? Result.Failure(CustomerErrors.IdempotencyConflict) : Result.Success();
                }, token), TransactionIsolation.Serializable, cancellationToken: ct);
            }
            Assert.True((await Execute("committed", committedResource, false)).IsSuccess);
            Assert.True((await Execute("committed", committedResource, true)).IsSuccess);
            Assert.True((await Execute("rejected", rejectedResource, true)).IsFailure);
            await using AsyncServiceScope readScope = provider.CreateAsyncScope();
            CustomersDbContext read = readScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            List<IdempotencyRecord> receipts = await read.Set<IdempotencyRecord>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(2, receipts.Count);
            IdempotencyRecord primary = Assert.Single(receipts, row => row.OperationName == "customers.fixture-void");
            Assert.Equal(2, primary.ResultVersion);
            Assert.Null(primary.ResourceId);
            Assert.Null(primary.Result);
            IdempotencyRecord secondary = Assert.Single(receipts, row => row.OperationName == "customers.fixture-secondary");
            Assert.Equal(committedResource, secondary.ResourceId);
            Assert.Equal(primary.CompletedAtUtc, secondary.CompletedAtUtc);
            Assert.Equal(committedResource, (await read.Set<Customer>().AsNoTracking().SingleAsync(ct)).Id);
        });

    internal sealed record Idem01Summary(int Count, string[] Codes, Idem01Nested Nested);
    internal sealed record Idem01HistoricalSummary(int Count, string[] Codes);
    internal sealed record Idem01Nested(int Count);
}
