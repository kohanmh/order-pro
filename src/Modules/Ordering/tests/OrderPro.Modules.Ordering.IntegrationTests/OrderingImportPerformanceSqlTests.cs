using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Commands.ImportOrderMethods;
using OrderPro.Modules.Ordering.Application.Methods.Commands.SaveOrderMethod;
using OrderPro.Modules.Ordering.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Methods;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class OrderingImportPerformanceSqlTests
{
    [Fact]
    public async Task Import_preserves_per_item_transactions_replays_and_partial_success_with_measured_sql_cost()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_ORDERING_TEST_SQLSERVER is not set.");
        }
        var admin = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        Assert.StartsWith("127.0.0.1,", admin.DataSource, StringComparison.Ordinal);
        string database = $"OrderPro_OrderingImport_{Guid.NewGuid():N}";
        var settings = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database, Pooling = false };
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var master = new SqlConnection(admin.ConnectionString);
        await master.OpenAsync(ct);
        try
        {
            DbContextOptions<OrderingDbContext> options = new DbContextOptionsBuilder<OrderingDbContext>()
                .UseSqlServer(settings.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "ordering")).Options;
            await using (var context = new OrderingDbContext(options))
            {
                await context.Database.MigrateAsync(ct);
            }
            var actor = Guid.NewGuid();
            var metrics = new List<Measurement>();
            await RunAsync("warmup", "warmup", 10);
            metrics.Add(await RunAsync("fresh", "fresh", 200));
            metrics.Add(await RunAsync("replay", "fresh", 200));
            await RunAsync("mixed-seed", "mixed", 100);
            metrics.Add(await RunAsync("mixed", "mixed", 200));
            // Failed item is not reserved permanently: the same key can be corrected.
            metrics.Add(await RunAsync("reject", "rejection", 1, invalid: true));
            metrics.Add(await RunAsync("correct", "rejection", 1));
            await using var verify = new SqlConnection(settings.ConnectionString);
            await verify.OpenAsync(ct);
            Assert.Equal(411, await verify.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.PaymentMethods WHERE Code LIKE 'bench-%';"));
            Assert.Equal(411, await verify.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ordering.IdempotencyRecords WHERE OperationName=N'save_payment_method' AND CompletedAtUtc IS NOT NULL AND IdempotencyKey LIKE 'bench-%';"));
            string? output = Environment.GetEnvironmentVariable("ORDERPRO_ORDERING_IMPORT_RESULTS");
            if (!string.IsNullOrWhiteSpace(output))
            {
                await File.WriteAllTextAsync(output, JsonSerializer.Serialize(metrics, JsonSerializerOptions.Web), ct);
            }

            async Task<Measurement> RunAsync(string phase, string key, int size, bool invalid = false)
            {
                await using var context = new OrderingDbContext(options);
                var sql = (SqlConnection)context.Database.GetDbConnection();
                await context.Database.OpenConnectionAsync(ct);
                await sql.ExecuteScalarAsync<int>("SELECT 1;");
                sql.StatisticsEnabled = true;
                var handler = new SaveOrderMethodCommandHandler(
                    new PaymentMethodCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)),
                    new DeliveryMethodCommandRepository(OrderingPersistenceFixture.RepositoryContext(context)),
                    OrderingPersistenceFixture.Idempotency(context), new OrderingUnitOfWork(context), new TestClock());
                using ServiceProvider services = new ServiceCollection()
                    .AddSingleton<IRequestHandler<SaveOrderMethodCommand, Result<OrderMethodResponse>>>(handler)
                    .BuildServiceProvider();
                var import = new ImportOrderMethodsCommandHandler(new Mediator(services), new OrderingUnitOfWork(context));
                const string stats = "SELECT cpu_time AS Cpu, logical_reads AS Reads FROM sys.dm_exec_sessions WHERE session_id=@spid;";
                var session = new { spid = sql.ServerProcessId };
                (long Cpu, long Reads) before = await master.QuerySingleAsync<(long, long)>(stats, session);
                sql.ResetStatistics();
                ImportOrderMethodRow[] rows = Enumerable.Range(1, size).Select(i => new ImportOrderMethodRow($"bench-{key}-{i}", invalid ? "" : $"Fixture {i}", null, i, false, true, false, false)).ToArray();
                var request = new ImportOrderMethodsCommand(actor, "payment", false, $"bench-{key}", rows);
                long allocatedBefore = GC.GetTotalAllocatedBytes(true);
                long timestamp = Stopwatch.GetTimestamp();
                Result<ImportOrderMethodsResponse> result = await import.Handle(request, ct);
                double elapsed = Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
                long allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
                IDictionary counters = sql.RetrieveStatistics();
                (long Cpu, long Reads) after = await master.QuerySingleAsync<(long, long)>(stats, session);
                Assert.True(result.IsSuccess);
                Assert.Equal(invalid ? 0 : size, result.Value.CreatedCount);
                Assert.Equal(invalid ? size : 0, result.Value.FailedCount);
                return new Measurement(phase, size, elapsed, Convert.ToInt64(counters["ServerRoundtrips"], CultureInfo.InvariantCulture),
                    after.Cpu - before.Cpu, after.Reads - before.Reads, allocated);
            }
        }
        finally
        {
            SqlConnection.ClearAllPools();
            if (await master.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.databases WHERE name=@database", new { database }) != 0)
            {
                await master.ExecuteAsync($"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
            }
        }
    }

    private sealed record Measurement(string Phase, int Items, double Milliseconds, long RoundTrips, long CpuMs, long LogicalReads, long AllocatedBytes);
    private sealed class TestClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now => DateTime.Now;
    }
}
