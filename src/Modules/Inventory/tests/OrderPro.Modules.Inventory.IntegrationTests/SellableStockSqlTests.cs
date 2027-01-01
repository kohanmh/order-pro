using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Bootstrapper;
using System.Data.Common;
using System.Diagnostics;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetBulkAvailableStock;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.IntegrationTests;

public sealed class SellableStockSqlTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    [InlineData(100)]
    [InlineData(101)]
    [InlineData(500)]
    public async Task Bulk_set_query_count_is_independent_of_pair_count(int pairCount)
    {
        await using Harness? harness = await Harness.TryOpenAsync();
        if (harness is null)
        {
            return;
        }

        BulkAvailableStockItem[] items =
        [
            .. Enumerable.Range(0, pairCount).Select(index =>
                new BulkAvailableStockItem(harness.ProductId(index), harness.WarehouseId))
        ];
        int before = harness.SqlCount;
        var watch = Stopwatch.StartNew();
        Result<IReadOnlyList<AvailableStockResponse>> result = await harness.Sender.Send(
            new GetBulkAvailableStockQuery(items),
            TestContext.Current.CancellationToken);
        watch.Stop();

        Assert.True(result.IsSuccess);
        Assert.Equal(pairCount, result.Value.Count);
        Assert.Equal(1, harness.SqlCount - before);
        Console.WriteLine($"bulk-pairs={pairCount} sql={harness.SqlCount - before} elapsedMs={watch.Elapsed.TotalMilliseconds:F3}");
    }

    [Fact]
    public async Task Bulk_preserves_order_duplicates_missing_inactive_negative_reserved_and_quarantine()
    {
        await using Harness? harness = await Harness.TryOpenAsync();
        if (harness is null)
        {
            return;
        }

        Guid found = harness.ProductId(0);
        var missing = Guid.NewGuid();
        Guid inactive = harness.ProductId(1);
        BulkAvailableStockItem[] items =
        [
            new BulkAvailableStockItem(found, harness.WarehouseId),
            new BulkAvailableStockItem(missing, harness.WarehouseId),
            new BulkAvailableStockItem(found, harness.WarehouseId),
            new BulkAvailableStockItem(inactive, harness.WarehouseId)
        ];

        Result<IReadOnlyList<AvailableStockResponse>> result = await harness.Sender.Send(
            new GetBulkAvailableStockQuery(items),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value.Count);
        Assert.True(result.Value[0].Found);
        Assert.Equal(found, result.Value[0].ProductId);
        Assert.False(result.Value[1].Found);
        Assert.True(result.Value[2].Found);
        Assert.False(result.Value[3].Found);
        Assert.Equal(harness.ExpectedAvailable, result.Value[0].Available);
    }

    [Fact]
    public async Task Concurrent_last_unit_reservation_does_not_exceed_stock()
    {
        await using Harness? harness = await Harness.TryOpenAsync(onHand: 1m, seedAdjustments: false);
        if (harness is null)
        {
            return;
        }

        Guid productId = harness.ProductId(0);
        Task<Result>[] attempts =
        [
            harness.ReserveAsync(productId, 1),
            harness.ReserveAsync(productId, 1)
        ];
        Result[] results = await Task.WhenAll(attempts);
        Assert.Equal(1, results.Count(result => result.IsSuccess));
        Assert.Equal(1m, await harness.ReservedAsync());
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly AsyncServiceScope scope;
        private readonly InventoryDbContext context;
        private readonly CountingConnections connections;
        private readonly InventorySqlReadPrincipal principal;
        private readonly Guid branchId;
        private readonly Guid[] products;

        private Harness(
            ServiceProvider provider,
            AsyncServiceScope scope,
            InventoryDbContext context,
            CountingConnections connections, InventorySqlReadPrincipal principal,
            Guid warehouseId,
            Guid branchId,
            Guid[] products,
            decimal expectedAvailable)
        {
            this.provider = provider;
            this.scope = scope;
            this.context = context;
            this.connections = connections;
            this.principal = principal;
            WarehouseId = warehouseId;
            this.branchId = branchId;
            this.products = products;
            ExpectedAvailable = expectedAvailable;
        }

        public ISender Sender => scope.ServiceProvider.GetRequiredService<ISender>();
        public Guid WarehouseId { get; }
        public int SqlCount => connections.Opens;
        public decimal ExpectedAvailable { get; }

        public Guid ProductId(int index) => products[index];

        public static async Task<Harness?> TryOpenAsync(decimal onHand = 12m, bool seedAdjustments = true)
        {
            string? server = Environment.GetEnvironmentVariable("ORDERPRO_INVENTORY_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(server))
            {
                Assert.Skip("ORDERPRO_INVENTORY_TEST_SQLSERVER is not set.");
                return null;
            }

            if (!IsLocalDisposableTarget(server))
            {
                Assert.Skip("SQL target is not a confirmed local disposable server.");
                return null;
            }

            var db = new SqlConnectionStringBuilder(server)
            {
                InitialCatalog = $"OrderPro_Inventory_Stock_{Guid.NewGuid():N}"
            };
            var principal = new InventorySqlReadPrincipal(server, db.InitialCatalog);
            await principal.CreateAsync(TestContext.Current.CancellationToken);
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:WriteDatabase"] = db.ConnectionString,
                ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
            }).Build();
            var connections = new CountingConnections(principal.ConnectionString);
            ServiceProvider provider = new ServiceCollection()
                .AddLogging()
                .AddSingleton<InsertOutboxMessagesInterceptor>()
                .AddSingleton<IDateTimeProvider, FixedClock>()
                .AddSingleton<IEventBus, NoExternalBus>()
                .AddMediatR(mediator => mediator.RegisterServicesFromAssembly(System.Reflection.Assembly.Load("OrderPro.Modules.Inventory.Application")))
                .AddInventoryModule(configuration)
                .AddKeyedSingleton<OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory>(typeof(OrderPro.Modules.Inventory.Infrastructure.InventoryQueryModule), connections)
                .BuildServiceProvider();
            AsyncServiceScope scope = provider.CreateAsyncScope();
            InventoryDbContext context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            await principal.GrantAsync(TestContext.Current.CancellationToken);

            var branchId = Guid.NewGuid();
            Warehouse warehouse = Warehouse.Create("Stock warehouse", "STOCK", branchId).Value;
            warehouse.SetDistributorManaged(true);
            Guid[] products = [.. Enumerable.Range(0, 500).Select(_ => Guid.NewGuid())];
            decimal quarantine = seedAdjustments ? 2m : 0m;
            var stocks = new List<Stock>
            {
                Stock.Create(products[0], warehouse.Id, onHand, quarantine, DateTime.UtcNow).Value
            };
            Stock inactive = Stock.Create(products[1], warehouse.Id, 9m, 0m, DateTime.UtcNow).Value;
            Assert.True(inactive.Archive().IsSuccess);
            stocks.Add(inactive);
            for (int index = 2; index < products.Length; index++)
            {
                stocks.Add(Stock.Create(products[index], warehouse.Id, 8m, 0m, DateTime.UtcNow).Value);
            }

            context.Add(warehouse);
            context.AddRange(stocks);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
            if (seedAdjustments)
            {
                Stock reserved = await context.Set<Stock>().SingleAsync(row => row.ProductId == products[0], TestContext.Current.CancellationToken);
                Assert.True(reserved.Reserve(3m, DateTime.UtcNow).IsSuccess);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            context.ChangeTracker.Clear();

            decimal expected = seedAdjustments ? Math.Max(0, onHand - 3m - 2m) : onHand;
            return new Harness(provider, scope, context, connections, principal, warehouse.Id, branchId, products, expected);
        }

        public async Task<Result> ReserveAsync(Guid productId, int quantity)
        {
            await using AsyncServiceScope reserveScope = provider.CreateAsyncScope();
            ISender sender = reserveScope.ServiceProvider.GetRequiredService<ISender>();
            return await sender.Send(
                new ReserveOrderStockCommand(
                    Guid.NewGuid(),
                    [new ReserveOrderStockItem(productId, quantity, Guid.NewGuid(), branchId)]),
                TestContext.Current.CancellationToken);
        }

        public async Task<decimal> ReservedAsync() =>
            await context.Set<Stock>().Where(row => row.ProductId == products[0]).Select(row => row.ReservedQuantity)
                .SingleAsync(TestContext.Current.CancellationToken);

        public async ValueTask DisposeAsync()
        {
            await context.Database.EnsureDeletedAsync(CancellationToken.None);
            await scope.DisposeAsync();
            await provider.DisposeAsync();
            await principal.DisposeAsync();
        }

        private static bool IsLocalDisposableTarget(string server)
        {
            var builder = new SqlConnectionStringBuilder(server);
            string dataSource = builder.DataSource;
            return dataSource.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                || dataSource.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || dataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
                || dataSource.StartsWith(".\\", StringComparison.Ordinal);
        }
    }

    private sealed class CountingConnections(string connectionString) : OrderPro.BuildingBlocks.Application.Data.IDbConnectionFactory
    {
        public int Opens { get; private set; }

        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            Opens++;
            var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = new(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class NoExternalBus : IEventBus
    {
        public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
            where T : IIntegrationEvent => throw new NotSupportedException();
    }
}
