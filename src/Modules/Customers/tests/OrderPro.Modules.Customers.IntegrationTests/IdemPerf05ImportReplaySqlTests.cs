using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Theory]
    [InlineData("customer", false, 2)]
    [InlineData("store", false, 2)]
    [InlineData("vendor", false, 1)]
    [InlineData("vendor", true, 1)]
    public Task Perf05_import_replay_does_not_scan_per_item_or_track_committed_receipts(
        string operation, bool distinctStores, int expectedTransactions)
    {
        const int size = 201;
        var pricing = new ImportBenchmarkPricing();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope observerScope = provider.CreateAsyncScope();
            CustomersDbContext observerDb = observerScope.ServiceProvider.GetRequiredService<CustomersDbContext>();
            await using var observer = new SqlConnection(observerDb.Database.GetConnectionString()!);
            await observer.OpenAsync(ct);
            var metrics = new ImportBenchmarkMetrics { DatabaseFilter = observer.Database };
            using IDisposable diagnostics = DiagnosticListener.AllListeners.Subscribe(metrics);
            await PrepareAsync(provider, observer, pricing, operation, size, distinctStores, ct);
            object[] items = MakeItems(operation, size, "perf05", pricing);
            Assert.All(await RunItemsAsync(provider, operation, items, metrics, ct), item => Assert.True(item.Succeeded, item.Error));
            string before = await StateAsync(observer, ct);
            pricing.Calls = 0;
            metrics.Reset();
            metrics.Active = true;
            (bool Succeeded, string? Error)[] replay;
            try
            {
                replay = await RunItemsAsync(provider, operation, items, metrics, ct);
            }
            finally
            {
                metrics.Active = false;
            }
            Assert.Equal(size, replay.Length);
            Assert.All(replay, item => Assert.True(item.Succeeded, item.Error));
            Assert.Equal(before, await StateAsync(observer, ct));
            Assert.Equal(0, pricing.Calls);
            Assert.Equal(0, metrics.PeakTrackedReceipts);
            Assert.Equal(operation == "vendor" ? (size + 499) / 500 : expectedTransactions, metrics.Sql["reserveBatch"].Count);
            Assert.False(metrics.Sql.ContainsKey("reserve"));
            Assert.Equal(expectedTransactions, metrics.Transactions.Count);
            // Entry guards and SaveChanges/Outbox legitimately detect once or more per
            // transaction. This budget permits that work but rejects any per-item full scan.
            Assert.InRange(metrics.DetectChanges.Count, 0L, expectedTransactions * 8L);
        }, services =>
        {
            services.AddHttpContextAccessor();
            services.AddSingleton<IPricingVendorDirectoryApi>(pricing);
        }, useMigrations: true, poolConnections: true);
    }
}
