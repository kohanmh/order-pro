using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    private static async Task RunOutboxBenchmarkAsync(ServiceProvider first, ServiceProvider second, CancellationToken ct)
    {
        string? output = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_OUTBOX_BENCHMARK");
        if (string.IsNullOrEmpty(output))
        {
            return;
        }

        string? volumeSetting = Environment.GetEnvironmentVariable("ORDERPRO_CUSTOMERS_OUTBOX_BENCHMARK_VOLUMES");
        int[] volumes = volumeSetting is null ? [1_000, 10_000, 50_000]
            : JsonSerializer.Deserialize<int[]>(volumeSetting)!;
        await using AsyncServiceScope owner = first.CreateAsyncScope();
        OtherOutboxTestDb db = owner.ServiceProvider.GetRequiredService<OtherOutboxTestDb>();
        using var process = Process.GetCurrentProcess();
        foreach (int volume in volumes)
        {
            DateTime since = await db.Database.SqlQueryRaw<DateTime>("SELECT SYSUTCDATETIME() AS [Value]").SingleAsync(ct);
            int staged = 0;
            while (staged < volume)
            {
                await using AsyncServiceScope batch = first.CreateAsyncScope();
                ITransactionalEventPublisher<OtherOutboxTestModule> publisher =
                    batch.ServiceProvider.GetRequiredService<ITransactionalEventPublisher<OtherOutboxTestModule>>();
                for (int i = 0; i < 250 && staged < volume; i++, staged++)
                {
                    await publisher.PublishAsync(new SharedOutboxProbe(Guid.NewGuid(), DateTime.UtcNow, "benchmark"), ct);
                }

                await batch.ServiceProvider.GetRequiredService<OtherOutboxTestDb>().SaveChangesAsync(ct);
            }

            TimeSpan cpu = process.TotalProcessorTime;
            long started = Stopwatch.GetTimestamp();
            await Task.WhenAll(DrainAsync(first, ct), DrainAsync(second, ct));
            TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
            process.Refresh();
            LatencySummary summary = await db.Database.SqlQuery<LatencySummary>($"""
                SELECT TOP (1) COUNT(*) OVER () AS Delivered,
                    PERCENTILE_CONT(0.50) WITHIN GROUP (ORDER BY DATEDIFF_BIG(millisecond, EnqueuedAt, DeliveredAt)) OVER () AS P50,
                    PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY DATEDIFF_BIG(millisecond, EnqueuedAt, DeliveredAt)) OVER () AS P95,
                    PERCENTILE_CONT(0.99) WITHIN GROUP (ORDER BY DATEDIFF_BIG(millisecond, EnqueuedAt, DeliveredAt)) OVER () AS P99
                FROM other_outbox_test.ModuleOutboxMessages
                WHERE EnqueuedAt >= {since} AND DeliveredAt IS NOT NULL
                """).SingleAsync(ct);
            Assert.Equal(volume, summary.Delivered);
            SqlWorkload workload = await db.Database.SqlQueryRaw<SqlWorkload>("""
                SELECT COALESCE(SUM(q.total_logical_reads), 0) AS LogicalReads,
                    COALESCE(SUM(q.execution_count), 0) AS Executions,
                    COUNT(*) AS PlanEntries
                FROM sys.dm_exec_query_stats q
                CROSS APPLY sys.dm_exec_sql_text(q.sql_handle) s
                CROSS APPLY sys.dm_exec_plan_attributes(q.plan_handle) a
                WHERE a.attribute = 'dbid' AND CONVERT(int,a.value) = DB_ID()
                    AND s.text LIKE N'%OUTPUT INSERTED.%' AND s.text LIKE N'%other_outbox_test%'
                """).SingleAsync(ct);
            string result = JsonSerializer.Serialize(new
            {
                volume, summary.P50, summary.P95, summary.P99,
                elapsed.TotalSeconds, Throughput = volume / elapsed.TotalSeconds,
                CpuSeconds = (process.TotalProcessorTime - cpu).TotalSeconds,
                WorkingSetMb = process.WorkingSet64 / (1024d * 1024d),
                workload.LogicalReads, workload.Executions, workload.PlanEntries
            });
            await File.AppendAllLinesAsync(output, [result], ct);
        }
    }

    private static async Task DrainAsync(ServiceProvider provider, CancellationToken ct)
    {
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        ModuleOutboxDispatcher<OtherOutboxTestDb> dispatcher =
            scope.ServiceProvider.GetRequiredService<ModuleOutboxDispatcher<OtherOutboxTestDb>>();
        while (await dispatcher.DispatchBatchAsync(ct) > 0)
        {
            ct.ThrowIfCancellationRequested();
        }
    }

    private sealed record LatencySummary(int Delivered, double P50, double P95, double P99);

    private sealed record SqlWorkload(long LogicalReads, long Executions, int PlanEntries);
}
