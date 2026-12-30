using System.Data;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Integrations.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static readonly int[] Perf04StoreCounts = [0, 1, 10, 100, 200, 500, 1000, 5000];

    [Fact]
    public Task Perf04_vendor_uniqueness_keys_are_set_based_untracked_and_correlated() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope seed = provider.CreateAsyncScope();
            CustomersDbContext seedDb = seed.ServiceProvider.GetRequiredService<CustomersDbContext>();
            await using var observer = new SqlConnection(seedDb.Database.GetConnectionString());
            await observer.OpenAsync(ct);
            await PrepareAsync(provider, observer, new ImportBenchmarkPricing(), "vendor", 5003, true, ct);
            IStoreCommandRepository seedRepo = seed.ServiceProvider.GetRequiredService<IStoreCommandRepository>();
            for (int i = 0; i < 5000; i++)
            {
                seedRepo.InsertVendorBranch(StoreVendorBranch.Create(BenchId(12, i), BenchId(2, i), BenchId(3, i), BenchId(4, i), BenchId(3, i)).Value);
            }
            // Two vendors at the first store, the same vendor at another store, and unrelated keys.
            seedRepo.InsertVendorBranch(StoreVendorBranch.Create(BenchId(12, 5000), BenchId(2, 0), BenchId(3, 5000), BenchId(4, 5000), BenchId(3, 5000)).Value);
            seedRepo.InsertVendorBranch(StoreVendorBranch.Create(BenchId(12, 5001), BenchId(2, 5001), BenchId(3, 0), BenchId(4, 0), BenchId(3, 0)).Value);
            await seed.ServiceProvider.GetRequiredService<ICustomersUnitOfWork>().SaveChangesAsync(ct);

            await using AsyncServiceScope owner = provider.CreateAsyncScope();
            IServiceProvider services = owner.ServiceProvider;
            CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
            IStoreCommandRepository repo = services.GetRequiredService<IStoreCommandRepository>();
            ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
            ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
            string? bulkSql = null;
            string? scalarSql = null;
            var metrics = new ImportBenchmarkMetrics { ContextFilter = db.ContextId.InstanceId, DatabaseFilter = observer.Database };
            using IDisposable diagnostics = DiagnosticListener.AllListeners.Subscribe(metrics);
            Assert.True((await tx.ExecuteAsync(uow, async token =>
            {
                foreach (int count in Perf04StoreCounts)
                {
                    Guid[] ids = Enumerable.Range(0, count).Select(i => BenchId(2, i)).ToArray();
                    metrics.Reset();
                    metrics.Active = true;
                    IReadOnlyList<(Guid StoreId, Guid VendorId)> keys;
                    try
                    {
                        keys = await repo.ListVendorKeysByStoreIdsAsync(ids, token);
                    }
                    finally
                    {
                        metrics.Active = false;
                    }
                    long commands = metrics.Sql.Values.Sum(counter => counter.Count);
                    Assert.Equal(count == 0 ? 0L : 1L, commands);
                    Assert.Equal(count == 0 ? 0 : count + 1, keys.Count);
                    Assert.All(keys, key => Assert.Contains(key.StoreId, ids));
                    Assert.Equal(keys.Count, keys.Distinct().Count());
                    Assert.Empty(db.ChangeTracker.Entries<StoreVendorBranch>());
                    if (count == 5000)
                    {
                        bulkSql = metrics.LastVendorMappingSql;
                        Assert.Equal(1, metrics.LastVendorMappingParameterCount);
                    }
                }

                IReadOnlyList<(Guid StoreId, Guid VendorId)> duplicateInput = await repo.ListVendorKeysByStoreIdsAsync(
                    [BenchId(2, 0), BenchId(2, 0), BenchId(2, 5000), BenchId(2, 5001), Guid.NewGuid()], token);
                Assert.Equal(3, duplicateInput.Count);
                Assert.Contains((BenchId(2, 0), BenchId(3, 0)), duplicateInput);
                Assert.Contains((BenchId(2, 0), BenchId(3, 5000)), duplicateInput);
                Assert.Contains((BenchId(2, 5001), BenchId(3, 0)), duplicateInput);

                // Independently exercise the unchanged original scalar repository operation
                // under the same transaction, on the same data, to establish the exact N+1 budget.
                metrics.Reset();
                metrics.Active = true;
                var scalarKeys = new HashSet<(Guid StoreId, Guid VendorId)>();
                try
                {
                    for (int i = 0; i < 5000; i++)
                    {
                        IReadOnlyList<StoreVendorBranch> mappings = await repo.ListVendorBranchesAsync(BenchId(2, i), token);
                        foreach (StoreVendorBranch mapping in mappings)
                        {
                            scalarKeys.Add((mapping.StoreId, mapping.VendorId));
                        }
                    }
                }
                finally
                {
                    metrics.Active = false;
                }
                Assert.Equal(5000L, metrics.Sql.Values.Sum(counter => counter.Count));
                scalarSql = metrics.LastVendorMappingSql;
                IReadOnlyList<(Guid StoreId, Guid VendorId)> bulk = await repo.ListVendorKeysByStoreIdsAsync(
                    Enumerable.Range(0, 5000).Select(i => BenchId(2, i)).ToArray(), token);
                Assert.True(scalarKeys.SetEquals(bulk));
                Assert.Empty(db.ChangeTracker.Entries<StoreVendorBranch>());
                using var cancelled = new CancellationTokenSource();
                await cancelled.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repo.ListVendorKeysByStoreIdsAsync([BenchId(2, 0)], cancelled.Token));
                return Result.Success();
            }, TransactionIsolation.Serializable, ct)).IsSuccess);

            // Replay the exact generated SQL with its single JSON parameter and capture the actual
            // plan on the isolated populated table. No production query is changed for diagnostics.
            Assert.NotNull(bulkSql);
            Match parameter = Regex.Match(bulkSql, @"OPENJSON[(](@[A-Za-z0-9_]+)[)]", RegexOptions.CultureInvariant);
            Assert.True(parameter.Success, bulkSql);
            await using SqlCommand planCommand = observer.CreateCommand();
#pragma warning disable CA2100 // Observed EF SQL; synthetic IDs supplied only as one parameter.
            planCommand.CommandText = $"SET STATISTICS XML ON; {bulkSql} SET STATISTICS XML OFF;";
#pragma warning restore CA2100
            planCommand.Parameters.Add(parameter.Groups[1].Value, SqlDbType.NVarChar, -1).Value =
                JsonSerializer.Serialize(Enumerable.Range(0, 5000).Select(i => BenchId(2, i)));
            await using SqlDataReader planReader = await planCommand.ExecuteReaderAsync(ct);
            int rows = 0;
            while (await planReader.ReadAsync(ct))
            {
                rows++;
            }
            Assert.Equal(5001, rows);
            Assert.True(await planReader.NextResultAsync(ct));
            Assert.True(await planReader.ReadAsync(ct));
            string planXml = planReader.GetString(0);
            var plan = XDocument.Parse(planXml);
            XNamespace ns = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
            Assert.Contains(plan.Descendants(ns + "Object"), node =>
                ((string?)node.Attribute("Table"))?.Contains("StoreVendorBranches", StringComparison.Ordinal) == true);
            string? planPath = Environment.GetEnvironmentVariable("ORDERPRO_PERF04_PLAN");
            if (!string.IsNullOrWhiteSpace(planPath))
            {
                await File.WriteAllTextAsync(planPath, planXml, ct);
            }
            await planReader.DisposeAsync();
            Assert.NotNull(scalarSql);
            Match scalarParameter = Regex.Match(scalarSql, @"= (@[A-Za-z0-9_]+)", RegexOptions.CultureInvariant);
            Assert.True(scalarParameter.Success, scalarSql);
            await using SqlCommand oldPlanCommand = observer.CreateCommand();
#pragma warning disable CA2100 // Observed EF SQL; test value remains parameterized.
            oldPlanCommand.CommandText = $"SET STATISTICS XML ON; {scalarSql} SET STATISTICS XML OFF;";
#pragma warning restore CA2100
            oldPlanCommand.Parameters.Add(scalarParameter.Groups[1].Value, SqlDbType.UniqueIdentifier).Value = BenchId(2, 0);
            await using SqlDataReader oldPlanReader = await oldPlanCommand.ExecuteReaderAsync(ct);
            int oldRows = 0;
            while (await oldPlanReader.ReadAsync(ct))
            {
                oldRows++;
            }
            Assert.Equal(2, oldRows);
            Assert.True(await oldPlanReader.NextResultAsync(ct));
            Assert.True(await oldPlanReader.ReadAsync(ct));
            if (!string.IsNullOrWhiteSpace(planPath))
            {
                await File.WriteAllTextAsync(Path.ChangeExtension(planPath, ".scalar.xml"), oldPlanReader.GetString(0), ct);
            }
        }, poolConnections: true, useMigrations: true);

    [Fact]
    public Task Perf04_ordered_archive_upsert_and_replay_keep_business_and_receipt_state()
    {
        var vendor = Guid.NewGuid();
        var otherVendor = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        var branchC = Guid.NewGuid();
        var branchD = Guid.NewGuid();
        var pricing = new CommandVendorBranches(
        [
            new(branchA, "A", "A", vendor, "V"), new(branchB, "B", "B", vendor, "V"),
            new(branchC, "C", "C", vendor, "V"), new(branchD, "D", "D", otherVendor, "Other")
        ]);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid first, Guid second) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            var original = new ImportStoreVendorBranchItem(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "initial", first, vendor, branchA);
            Assert.True(Assert.Single((await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand([original]), ct)).Value.Results).Succeeded);
            var missing = new ImportStoreVendorBranchItem(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "missing", Guid.NewGuid(), vendor, branchA);
            var replacement = new ImportStoreVendorBranchItem(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "replacement", first, vendor, branchB);
            ImportStoreVendorBranchItem otherStore = replacement with { Id = Guid.NewGuid(), StoreId = second, IdempotencyKey = "other-store" };
            var other = new ImportStoreVendorBranchItem(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "create-other", first, otherVendor, branchD);
            ImportStoreVendorBranchItem[] items =
            [
                missing,
                original with { Id = Guid.NewGuid(), VendorBranchId = branchD, IdempotencyKey = "wrong-owner" },
                original with { Id = Guid.NewGuid(), VendorBranchId = branchC, IdempotencyKey = "vendor-conflict" },
                original with { Action = ImportStoreVendorBranchActions.Archive, IdempotencyKey = "archive-original" },
                replacement,
                replacement with { Id = Guid.NewGuid(), IdempotencyKey = "identical-pair" },
                otherStore,
                other,
                other with { Action = ImportStoreVendorBranchActions.Archive, IdempotencyKey = "archive-other" }
            ];
            Result<ImportStoreVendorBranchesResult> result = await SendCommandAsync(provider, new ImportStoreVendorBranchesCommand(items), ct);
            Assert.True(result.IsSuccess);
            Assert.Equal(items.Select(x => x.Id), result.Value.Results.Select(x => x.Id));
            Assert.Equal(StoreErrors.NotFound(missing.StoreId).Code, result.Value.Results[0].ErrorCode);
            Assert.Equal(StoreErrors.VendorBranchMismatch.Code, result.Value.Results[1].ErrorCode);
            Assert.Equal(StoreErrors.VendorAlreadyHasBranch.Code, result.Value.Results[2].ErrorCode);
            Assert.All(result.Value.Results.Skip(3), row => Assert.True(row.Succeeded, row.ErrorCode));

            // Replaying the successful operations must not reconstruct the archived mappings.
            Result<ImportStoreVendorBranchesResult> replay = await SendCommandAsync(provider,
                new ImportStoreVendorBranchesCommand(items.Skip(3).ToArray()), ct);
            Assert.All(replay.Value.Results, row => Assert.True(row.Succeeded, row.ErrorCode));
            Result<ImportStoreVendorBranchesResult> conflict = await SendCommandAsync(provider,
                new ImportStoreVendorBranchesCommand([replacement with { VendorBranchId = branchA }]), ct);
            Assert.Equal(CustomerErrors.IdempotencyConflict.Code, Assert.Single(conflict.Value.Results).ErrorCode);
            await VerifyCommandStateAsync(provider, async db =>
            {
                List<StoreVendorBranch> mappings = await db.Set<StoreVendorBranch>().ToListAsync(ct);
                Assert.Equal(2, mappings.Count);
                Assert.Contains(mappings, x => x.Id == replacement.Id && x.StoreId == first && x.VendorBranchId == branchB);
                Assert.Contains(mappings, x => x.Id == otherStore.Id && x.StoreId == second && x.VendorBranchId == branchB);
                Assert.Equal(7, await db.Set<IdempotencyRecord>().CountAsync(ct));
                Assert.Equal(0, await db.Set<IdempotencyRecord>().CountAsync(x => x.CompletedAtUtc == null, ct));
            });
        }, services => services.AddSingleton<IPricingClient>(pricing), useMigrations: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Perf04_failed_or_cancelled_save_rolls_back_mappings_and_receipts_before_retry(bool cancel)
    {
        var vendor = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var pricing = new CommandVendorBranches([new(branch, "Branch", "B", vendor, "Vendor")]);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid first, Guid second) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            var request = new ImportStoreVendorBranchesCommand(
            [
                new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "rollback-a", first, vendor, branch),
                new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, "rollback-b", second, vendor, branch)
            ]);
            await using (AsyncServiceScope scope = provider.CreateAsyncScope())
            {
                CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
                ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
                using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(ct);
                bool reachedSave = false;
                db.SavingChanges += (_, _) =>
                {
                    reachedSave = true;
                    Assert.Equal(2, db.ChangeTracker.Entries<StoreVendorBranch>().Count(entry => entry.State == EntityState.Added));
                    if (cancel)
                    {
                        cancelled.Cancel();
                        cancelled.Token.ThrowIfCancellationRequested();
                    }
                    throw new InvalidOperationException("Synthetic failure after VendorBranch staging.");
                };
                if (cancel)
                {
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.Send(request, cancelled.Token));
                }
                else
                {
                    await Assert.ThrowsAsync<InvalidOperationException>(() => sender.Send(request, cancelled.Token));
                }
                Assert.True(reachedSave);
            }

            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Empty(await db.Set<StoreVendorBranch>().ToListAsync(ct));
                Assert.Empty(await db.Set<IdempotencyRecord>().ToListAsync(ct));
            });
            Result<ImportStoreVendorBranchesResult> retry = await SendCommandAsync(provider, request, ct);
            Assert.All(retry.Value.Results, row => Assert.True(row.Succeeded, row.ErrorCode));
            await VerifyCommandStateAsync(provider, async db =>
            {
                Assert.Equal(2, await db.Set<StoreVendorBranch>().CountAsync(ct));
                Assert.Equal(2, await db.Set<IdempotencyRecord>().CountAsync(row => row.CompletedAtUtc != null, ct));
            });
        }, services => services.AddSingleton<IPricingClient>(pricing), useMigrations: true);
    }

    [Fact]
    public Task Perf04_concurrent_store_vendor_identity_rules_preserved()
    {
        var vendor = Guid.NewGuid();
        var secondVendor = Guid.NewGuid();
        var thirdVendor = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        var branchC = Guid.NewGuid();
        var alternativeB = Guid.NewGuid();
        var pricing = new CommandVendorBranches(
        [
            new(branchA, "A", "A", vendor, "V"),
            new(branchB, "B", "B", secondVendor, "V2"),
            new(alternativeB, "B2", "B2", secondVendor, "V2"),
            new(branchC, "C", "C", thirdVendor, "V3")
        ]);
        return WithDatabaseAsync(async (provider, ct) =>
        {
            (_, Guid first, Guid second) = await SeedCustomerAndStoresAsync(provider, ct, includeOtherCustomer: true);
            Task<Result<ImportStoreVendorBranchesResult>> Send(Guid store, Guid owner, Guid branch, string key) =>
                SendCommandAsync(provider, new ImportStoreVendorBranchesCommand(
                    [new(Guid.NewGuid(), ImportStoreVendorBranchActions.Upsert, key, store, owner, branch)]), ct);
            Result<ImportStoreVendorBranchesResult>[] independent = await Task.WhenAll(
                Send(first, vendor, branchA, "store-a"), Send(second, vendor, branchA, "store-b"));
            Assert.All(independent, result => Assert.True(Assert.Single(result.Value.Results).Succeeded));
            Result<ImportStoreVendorBranchesResult>[] differentVendors = await Task.WhenAll(
                Send(first, secondVendor, branchB, "vendor-2"), Send(first, thirdVendor, branchC, "vendor-3"));
            Assert.All(differentVendors, result => Assert.True(Assert.Single(result.Value.Results).Succeeded));
            Result<ImportStoreVendorBranchesResult>[] competing = await Task.WhenAll(
                Send(second, secondVendor, branchB, "compete-a"), Send(second, secondVendor, alternativeB, "compete-b"));
            ImportStoreVendorBranchItemResult[] outcomes = competing.SelectMany(result => result.Value.Results).ToArray();
            Assert.Single(outcomes, row => row.Succeeded);
            Assert.Equal(StoreErrors.VendorAlreadyHasBranch.Code, Assert.Single(outcomes, row => !row.Succeeded).ErrorCode);
            await VerifyCommandStateAsync(provider, async db =>
            {
                List<StoreVendorBranch> mappings = await db.Set<StoreVendorBranch>().ToListAsync(ct);
                Assert.Equal(5, mappings.Count);
                Assert.Equal(5, mappings.Select(row => (row.StoreId, row.VendorId)).Distinct().Count());
                Assert.Equal(5, await db.Set<IdempotencyRecord>().CountAsync(row => row.CompletedAtUtc != null, ct));
                Assert.Equal(0, await db.Set<IdempotencyRecord>().CountAsync(row => row.CompletedAtUtc == null, ct));
            });
        }, services => services.AddSingleton<IPricingClient>(pricing), useMigrations: true);
    }
}
