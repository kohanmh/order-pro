using System.Diagnostics;
using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static readonly int[] Perf02InspectionPositions = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 499, 500, 999, 1000];
    private static readonly int[] Perf02BatchSizes = [0, 1, 200, 500, 501, 1000, 5000];
    private static readonly BusinessIdempotencyStatus[] Perf02ScopeOutcomes = [BusinessIdempotencyStatus.Replay, BusinessIdempotencyStatus.Replay,
        BusinessIdempotencyStatus.Available, BusinessIdempotencyStatus.Available];

    [Fact]
    public Task Perf02_batch_inspection_is_set_based_correlated_and_read_only() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            CustomersDbContext db = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            IBusinessIdempotency<CustomersWriteModule> executor = scope.ServiceProvider.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
            IBusinessIdempotencyStore<CustomersWriteModule> store = scope.ServiceProvider.GetRequiredService<IBusinessIdempotencyStore<CustomersWriteModule>>();
            const string operation = "customers.import-store-vendor-branch";
            const string scopeKey = "module";
            string fingerprint = BusinessIdempotencyFingerprint.ComputeVersion2("payload");
            string previous = BusinessIdempotencyFingerprint.Compute("payload");
            DateTime now = DateTime.UtcNow;

            Task<int> SeedAsync(string key, string digest, DateTime? completed, int version, string? payload = null,
                string operationName = operation, string receiptScope = scopeKey) =>
                db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO customers.IdempotencyRecords
                    (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResultVersion, Result, CompletedAtUtc)
                    VALUES ({Guid.NewGuid()}, {operationName}, {receiptScope}, {key}, {digest}, {version}, {payload}, {completed})
                    """, ct);

            await SeedAsync("Alias-Key", fingerprint, now, 2);
            await SeedAsync("pending", fingerprint, null, 2);
            await SeedAsync("invalid", fingerprint, now, 1);
            await SeedAsync("legacy", previous, now, 2);
            await SeedAsync("snapshot", fingerprint, now, 3, "42");
            await SeedAsync("other-op", fingerprint, now, 2, operationName: "customers.import-store");
            await SeedAsync("other-scope", fingerprint, now, 2, receiptScope: "other");
            int persisted = await db.Set<IdempotencyRecord>().CountAsync(ct);

            IdempotencyExecution<CustomersWriteModule, Result> Def(string key, string? digest = null) =>
                IdempotencyExecution<CustomersWriteModule>.Receipt(new IdempotencyOperation<CustomersWriteModule>(
                    operation, key, digest ?? fingerprint, CompatibleFingerprints: [previous]), IdempotencyStorage.NoResponse());

            IdempotencyExecution<CustomersWriteModule, Result>[] operations = Enumerable.Range(0, 1001).Select(i => Def($"missing-{i}")).ToArray();
            operations[0] = Def("Alias-Key");
            operations[1] = Def(" alias-key ");
            operations[2] = Def("Alias-Key", BusinessIdempotencyFingerprint.ComputeVersion2("changed"));
            operations[3] = Def("pending");
            operations[4] = Def("invalid");
            operations[5] = Def("legacy");
            operations[6] = Def("other-op");
            operations[7] = Def("other-scope");
            operations[8] = Def(" ");
            operations[9] = Def(new string('x', 161));
            operations[500] = operations[0];
            operations[1000] = operations[2];
            string dbCollation = await db.Database.SqlQueryRaw<string>("SELECT CONVERT(nvarchar(128),DATABASEPROPERTYEX(DB_NAME(),'Collation')) AS [Value]").SingleAsync(ct);
            Assert.False(string.IsNullOrEmpty(dbCollation));

            var metrics = new ImportBenchmarkMetrics { Active = true };
            using IDisposable diagnostics = DiagnosticListener.AllListeners.Subscribe(metrics);
            IReadOnlyList<IdempotencyInspection<Result>> results = await executor.InspectBatchAsync(operations, ct);
            metrics.Active = false;
            Assert.Equal(1001, results.Count);
            Assert.Equal(2, metrics.Sql["inspection"].Count);
            Assert.Single(metrics.Sql);
            Assert.Empty(db.ChangeTracker.Entries());
            Assert.Equal(persisted, await db.Set<IdempotencyRecord>().CountAsync(ct));

            // Independently compare every special/aliased key to the scalar implementation in SQL.
            foreach (int i in Perf02InspectionPositions)
            {
                IdempotencyInspection<Result> scalar = await executor.InspectAsync(operations[i], ct);
                Assert.Equal(scalar.Status, results[i].Status);
                Assert.Equal(scalar.HasResult, results[i].HasResult);
                if (scalar.HasResult)
                {
                    Assert.Equal(scalar.Result.IsSuccess, results[i].Result.IsSuccess);
                    Assert.Equal(scalar.Result.Error, results[i].Result.Error);
                }
            }
            Assert.Equal(IdempotencyInspectionStatus.Replay, results[0].Status);
            Assert.Equal(IdempotencyInspectionStatus.Conflict, results[2].Status);
            Assert.Equal(IdempotencyInspectionStatus.Incomplete, results[3].Status);
            Assert.Equal(IdempotencyInspectionStatus.InvalidEvidence, results[4].Status);
            Assert.Equal(IdempotencyInspectionStatus.Replay, results[5].Status);
            Assert.Equal(IdempotencyInspectionStatus.Available, results[6].Status);
            Assert.Equal(IdempotencyInspectionStatus.Available, results[7].Status);
            Assert.Equal(IdempotencyInspectionStatus.Conflict, results[8].Status);
            Assert.Equal(IdempotencyInspectionStatus.Conflict, results[9].Status);
            Assert.Equal(results[0].Status, results[500].Status);
            Assert.Equal(results[2].Status, results[1000].Status);

            BusinessIdempotencyRequest[] raw =
            [
                new(new(operation, "other", "other-scope"), fingerprint),
                new(new("customers.import-store", scopeKey, "other-op"), fingerprint),
                new(new(operation, scopeKey, "other-scope"), fingerprint),
                new(new(operation, scopeKey, "other-op"), fingerprint)
            ];
            IReadOnlyList<BusinessIdempotencyResult> rawResults = await store.InspectBatchAsync(raw, ct);
            Assert.Equal(Perf02ScopeOutcomes, rawResults.Select(x => x.Status));
            IdempotencyExecution<CustomersWriteModule, Result<int>> snapshot =
                IdempotencyExecution<CustomersWriteModule>.Typed(new IdempotencyOperation<CustomersWriteModule>(operation, "snapshot", fingerprint),
                    IdempotencyStorage.Snapshot(new IdempotencyResponse<int>(3, (JsonTypeInfo<int>)JsonSerializerOptions.Default.GetTypeInfo(typeof(int)))));
            Assert.Equal(42, Assert.Single(await executor.InspectBatchAsync([snapshot], ct)).Result.Value);
            IdempotencyExecution<CustomersWriteModule, Result> historic = IdempotencyExecution<CustomersWriteModule>.Receipt(
                new IdempotencyOperation<CustomersWriteModule>(operation, "historical-new", fingerprint,
                    HistoricalIdentity: new(operation, scopeKey, "legacy"), HistoricalFingerprints: [previous]), IdempotencyStorage.NoResponse());
            Assert.Equal(IdempotencyInspectionStatus.Replay, Assert.Single(await executor.InspectBatchAsync([historic], ct)).Status);
            Assert.Equal(IdempotencyInspectionStatus.Available,
                Assert.Single(await executor.InspectBatchAsync([Def("historical-new")], ct)).Status);

            foreach (int size in Perf02BatchSizes)
            {
                metrics.Reset();
                metrics.Active = true;
                IReadOnlyList<IdempotencyInspection<Result>> all = await executor.InspectBatchAsync(Enumerable.Range(0, size).Select(i => Def($"budget-{i}")).ToArray(), ct);
                metrics.Active = false;
                Assert.Equal(size, all.Count);
                Assert.All(all, x => Assert.Equal(IdempotencyInspectionStatus.Available, x.Status));
                Assert.Equal((size + 499) / 500, metrics.Sql.TryGetValue("inspection", out BenchCounter? counter) ? counter.Count : 0);
                Assert.Equal(size == 0 ? 0 : 1, metrics.Sql.Count);
            }
            Assert.Equal(persisted, await db.Set<IdempotencyRecord>().CountAsync(ct));
            Assert.Empty(db.ChangeTracker.Entries());

            // Obtain the actual plan for the exact shipped SQL on a populated index, not an
            // estimated plan for the seven-row correctness fixture.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO customers.IdempotencyRecords
                    (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResultVersion, CompletedAtUtc)
                SELECT NEWID(), {operation}, 'plan', CONCAT('plan-', n), {fingerprint}, 2, {now}
                FROM (SELECT TOP (10000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) n
                    FROM sys.all_objects a CROSS JOIN sys.all_objects b) seed;
                """, ct);
            string sql = metrics.BatchInspectionSql ?? throw new InvalidOperationException("Actual batch SQL was not observed.");
            await using var connection = new SqlConnection(db.Database.GetConnectionString());
            await connection.OpenAsync(ct);
            await using SqlCommand planCommand = connection.CreateCommand();
#pragma warning disable CA2100 // Observed parameterized production SQL; synthetic values remain parameters.
            planCommand.CommandText = $"SET STATISTICS XML ON; {sql} SET STATISTICS XML OFF;";
#pragma warning restore CA2100
            planCommand.Parameters.Add("@json", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(Enumerable.Range(9751, 500)
                .Select((index, ordinal) => new { ordinal, OperationName = operation, ScopeKey = "plan", Key = $"plan-{index}" }));
            await using SqlDataReader planReader = await planCommand.ExecuteReaderAsync(ct);
            int matched = 0;
            while (await planReader.ReadAsync(ct))
            {
                matched++;
            }
            Assert.Equal(250, matched);
            Assert.True(await planReader.NextResultAsync(ct));
            Assert.True(await planReader.ReadAsync(ct));
            string planXml = planReader.GetString(0);
            var plan = XDocument.Parse(planXml);
            XNamespace ns = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
            Assert.Contains(plan.Descendants(ns + "RelOp"), node =>
                (string?)node.Attribute("PhysicalOp") == "Index Seek" &&
                node.Descendants(ns + "Object").Any(index => ((string?)index.Attribute("Index"))?.Contains(
                    "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey", StringComparison.Ordinal) == true));
            string? planPath = Environment.GetEnvironmentVariable("ORDERPRO_PERF02_PLAN");
            if (!string.IsNullOrWhiteSpace(planPath))
            {
                await File.WriteAllTextAsync(planPath, planXml, ct);
            }
        }, useMigrations: true);

    [Fact]
    public Task Perf02_available_inspection_cannot_bypass_authoritative_reservation_after_commit_or_rollback() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope first = provider.CreateAsyncScope();
            await using AsyncServiceScope second = provider.CreateAsyncScope();
            IBusinessIdempotency<CustomersWriteModule> reader = second.ServiceProvider.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
            IdempotencyExecution<CustomersWriteModule, Result> request = IdempotencyExecution<CustomersWriteModule>.Receipt(new IdempotencyOperation<CustomersWriteModule>(
                "customers.import-store-vendor-branch", "race", BusinessIdempotencyFingerprint.ComputeVersion2("payload")),
                IdempotencyStorage.NoResponse());
            Assert.Equal(IdempotencyInspectionStatus.Available, Assert.Single(await reader.InspectBatchAsync([request], ct)).Status);

            async Task<Result> MutateAsync(IServiceProvider services, Func<CancellationToken, Task<Result>> stage)
            {
                ITransactionExecutor<ICustomersUnitOfWork> tx = services.GetRequiredService<ITransactionExecutor<ICustomersUnitOfWork>>();
                ICustomersUnitOfWork uow = services.GetRequiredService<ICustomersUnitOfWork>();
                IBusinessIdempotency<CustomersWriteModule> executor = services.GetRequiredService<IBusinessIdempotency<CustomersWriteModule>>();
                return await tx.ExecuteAsync(uow, token => executor.ExecuteAsync(request, stage, token), TransactionIsolation.Serializable, ct);
            }

            Assert.True((await MutateAsync(first.ServiceProvider, _ => Task.FromResult(Result.Failure(CustomerErrors.IdempotencyConflict)))).IsFailure);
            Assert.Equal(IdempotencyInspectionStatus.Available, Assert.Single(await reader.InspectBatchAsync([request], ct)).Status);
            Assert.True((await MutateAsync(first.ServiceProvider, _ => Task.FromResult(Result.Success()))).IsSuccess);
            Assert.True((await MutateAsync(second.ServiceProvider, _ => throw new InvalidOperationException("Replay attempted staging."))).IsSuccess);
            Assert.Equal(IdempotencyInspectionStatus.Replay, Assert.Single(await reader.InspectBatchAsync([request], ct)).Status);
            CustomersDbContext db = second.ServiceProvider.GetRequiredService<CustomersDbContext>();
            Assert.Equal(1, await db.Set<IdempotencyRecord>().CountAsync(ct));
        }, useMigrations: true);
}
