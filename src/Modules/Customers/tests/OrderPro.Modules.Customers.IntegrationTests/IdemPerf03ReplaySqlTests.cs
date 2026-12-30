using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Perf03_replay_uses_sql_identity_without_detecting_all_changes_and_preserves_staging() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            string fingerprint = BusinessIdempotencyFingerprint.ComputeVersion2("fixture-payload");
            string different = BusinessIdempotencyFingerprint.ComputeVersion2("different-payload");
            BusinessIdempotencyRequest Request(string key) => new(new("customers.fixture-replay", "module", key), fingerprint);
            BusinessIdempotencyRequest completed = Request("completed");
            BusinessIdempotencyRequest pending = Request("pending");
            BusinessIdempotencyRequest staged = Request("staged-key");
            DateTime now = DateTime.UtcNow;
            await using (AsyncServiceScope seed = provider.CreateAsyncScope())
            {
                IServiceProvider services = seed.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotencyStore<CustomersWriteModule> store = services.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                Assert.True((await tx.ExecuteAsync(uow, async token =>
                {
                    db.Add(Country.Create("Original", "XY"));
                    BusinessIdempotencyResult receipt = await store.ReserveAsync(completed, token);
                    Assert.Equal(BusinessIdempotencyStatus.Reserved, receipt.Status);
                    store.CompleteVersioned(receipt, IdempotencyCompletion.WithoutResponse(now));
                    Assert.Equal(BusinessIdempotencyStatus.Reserved, (await store.ReserveAsync(pending, token)).Status);
                    // Deliberately commit unfinished evidence in this disposable fixture.
                    return Result.Success();
                }, TransactionIsolation.Serializable, ct)).IsSuccess);
            }

            await using (AsyncServiceScope owner = provider.CreateAsyncScope())
            {
                IServiceProvider services = owner.ServiceProvider;
                CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
                IBusinessIdempotencyStore<CustomersWriteModule> store = services.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                Assert.True((await tx.ExecuteAsync(uow, async token =>
                {
                    Country country = await db.Set<Country>().SingleAsync(token);
                    country.Update("Updated after replay", "XY");
                    BusinessIdempotencyResult reservation = await store.ReserveAsync(staged, token);
                    Assert.Equal(BusinessIdempotencyStatus.Reserved, reservation.Status);
                    store.CompleteVersioned(reservation, IdempotencyCompletion.WithoutResponse(now));
                    var metrics = new ImportBenchmarkMetrics { Active = true, ContextFilter = db.ContextId.InstanceId, DatabaseFilter = db.Database.GetDbConnection().Database };
                    using IDisposable diagnostics = DiagnosticListener.AllListeners.Subscribe(metrics);
                    Assert.True(db.ChangeTracker.AutoDetectChangesEnabled);
                    BusinessIdempotencyResult replay = await store.ReserveAsync(completed, token);
                    Assert.Equal(BusinessIdempotencyStatus.Replay, replay.Status);
                    Assert.Equal(IdempotencyCompletion.NoResponseVersion, replay.ResultVersion);
                    Assert.True(db.ChangeTracker.AutoDetectChangesEnabled);
                    Assert.Equal(BusinessIdempotencyStatus.Conflict,
                        (await store.ReserveAsync(completed with { Fingerprint = different }, token)).Status);
                    Assert.Equal(BusinessIdempotencyStatus.Incomplete, (await store.ReserveAsync(pending, token)).Status);

                    // SQL collation resolves the alias to the exact primary key of the tracked
                    // staged completion. It is not durable until the enclosing transaction commits.
                    BusinessIdempotencyResult alias = await store.ReserveAsync(Request("STAGED-KEY"), token);
                    Assert.Equal(BusinessIdempotencyStatus.Incomplete, alias.Status);
                    Assert.Equal(staged.Identity, alias.StagedIdentity);
                    Assert.Equal(BusinessIdempotencyStatus.Conflict,
                        (await store.ReserveAsync(Request("STAGED-KEY") with { Fingerprint = different }, token)).Status);

                    // Preserve a caller's original setting as well as the normal enabled setting.
                    db.ChangeTracker.AutoDetectChangesEnabled = false;
                    try
                    {
                        Assert.Equal(BusinessIdempotencyStatus.Replay, (await store.ReserveAsync(completed, token)).Status);
                        Assert.False(db.ChangeTracker.AutoDetectChangesEnabled);
                        Assert.Single(db.ChangeTracker.Entries<IdempotencyRecord>());
                    }
                    finally
                    {
                        db.ChangeTracker.AutoDetectChangesEnabled = true;
                        metrics.Active = false;
                    }

                    Assert.Equal(0L, metrics.DetectChanges.Count);
                    Assert.Equal(6L, metrics.Sql["reserve"].Count);
                    Assert.Single(metrics.Sql);
                    return Result.Success();
                }, TransactionIsolation.Serializable, ct)).IsSuccess);
            }

            await using AsyncServiceScope observer = provider.CreateAsyncScope();
            CustomersDbContext observed = observer.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal("Updated after replay", (await observed.Set<Country>().AsNoTracking().SingleAsync(ct)).Name);
            Assert.Equal(3, await observed.Set<IdempotencyRecord>().CountAsync(ct));
            Assert.Equal(2, await observed.Set<IdempotencyRecord>().CountAsync(row => row.CompletedAtUtc != null, ct));
            IBusinessIdempotencyStore<CustomersWriteModule> read = observer.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
            Assert.Equal(BusinessIdempotencyStatus.Replay, (await read.InspectAsync(staged, ct)).Status);
            Assert.Equal(BusinessIdempotencyStatus.Replay, (await read.InspectAsync(completed, ct)).Status);
            Assert.Equal(BusinessIdempotencyStatus.Incomplete, (await read.InspectAsync(pending, ct)).Status);
        }, useMigrations: true);
}
