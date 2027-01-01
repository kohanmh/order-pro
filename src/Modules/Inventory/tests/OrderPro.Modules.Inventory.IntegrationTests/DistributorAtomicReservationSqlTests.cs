using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Bootstrapper;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.Modules.Inventory.IntegrationTests;

public sealed class DistributorAtomicReservationSqlTests
{
    [Fact]
    public async Task Reserve_is_atomic_idempotent_and_blocks_oversell()
    {
        await using Harness? harness = await Harness.TryOpenAsync(onHand: 1m);
        if (harness is null)
        {
            return;
        }

        var orderId = Guid.NewGuid();
        var lineId = Guid.NewGuid();
        var vendorOrderId = Guid.NewGuid();
        await harness.ReserveAsync(orderId, vendorOrderId, lineId, 1);
        await harness.ReserveAsync(orderId, vendorOrderId, lineId, 1);

        (decimal reserved, decimal distributor, decimal available) = await harness.ReadStockAsync();
        Assert.Equal(1m, reserved);
        Assert.Equal(1m, distributor);
        Assert.Equal(0m, available);
        Assert.Equal(1, await harness.ReservationCountAsync(orderId));

        var otherOrder = Guid.NewGuid();
        SqlException shortage = await Assert.ThrowsAsync<SqlException>(() =>
            harness.ReserveAsync(otherOrder, Guid.NewGuid(), Guid.NewGuid(), 1));
        Assert.Equal(51008, shortage.Number);
        (reserved, distributor, available) = await harness.ReadStockAsync();
        Assert.Equal(1m, reserved);
        Assert.Equal(0m, available);
    }

    [Fact]
    public async Task Concurrent_last_unit_allows_only_one_reservation()
    {
        await using Harness? harness = await Harness.TryOpenAsync(onHand: 1m);
        if (harness is null)
        {
            return;
        }

        Task<bool>[] attempts = [.. Enumerable.Range(0, 100).Select(_ => harness.TryReserveAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1))];
        bool[] results = await Task.WhenAll(attempts);
        Assert.Equal(1, results.Count(success => success));
        (decimal reserved, decimal distributor, decimal available) = await harness.ReadStockAsync();
        Assert.Equal(1m, reserved);
        Assert.Equal(1m, distributor);
        Assert.Equal(0m, available);
        Assert.Equal(1, await harness.ActiveReservationCountAsync());
    }

    [Fact]
    public async Task Snapshot_keeps_pending_reservation_and_rejects_replay_conflict()
    {
        await using Harness? harness = await Harness.TryOpenAsync(onHand: 100m);
        if (harness is null)
        {
            return;
        }

        var orderId = Guid.NewGuid();
        var vendorOrderId = Guid.NewGuid();
        await harness.ReserveAsync(orderId, vendorOrderId, Guid.NewGuid(), 20);
        (decimal reserved, _, decimal available) = await harness.ReadStockAsync();
        Assert.Equal(20m, reserved);
        Assert.Equal(80m, available);

        var batchId = Guid.NewGuid();
        var captured = new DateTime(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);
        await harness.ApplySnapshotAsync(batchId, 1, 80m, vendorOrderId, "Pending", included: false, invoiceId: null, captured);
        (reserved, decimal distributor, available) = await harness.ReadStockAsync();
        Assert.Equal(20m, reserved);
        Assert.Equal(20m, distributor);
        Assert.Equal(60m, available);

        await harness.ApplySnapshotAsync(batchId, 1, 80m, vendorOrderId, "Pending", included: false, invoiceId: null, captured);
        (reserved, distributor, available) = await harness.ReadStockAsync();
        Assert.Equal(20m, reserved);
        Assert.Equal(60m, available);

        SqlException stale = await Assert.ThrowsAsync<SqlException>(() =>
            harness.ApplySnapshotAsync(Guid.NewGuid(), 1, 70m, vendorOrderId, "Pending", included: false, invoiceId: null, captured));
        Assert.Equal(51014, stale.Number);
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly AsyncServiceScope scope;
        private readonly InventorySqlReadPrincipal principal;
        private readonly InventoryDbContext context;
        private readonly string connectionString;
        private readonly Guid branchId;
        private readonly Guid productId;
        private readonly Guid stockId;
        private readonly Guid vendorProductId = Guid.NewGuid();

        private Harness(
            ServiceProvider provider, InventorySqlReadPrincipal principal,
            AsyncServiceScope scope,
            InventoryDbContext context,
            string connectionString,
            Guid branchId,
            Guid productId,
            Guid stockId)
        {
            this.provider = provider;
            this.principal = principal;
            this.scope = scope;
            this.context = context;
            this.connectionString = connectionString;
            this.branchId = branchId;
            this.productId = productId;
            this.stockId = stockId;
        }

        public static async Task<Harness?> TryOpenAsync(decimal onHand)
        {
            string? server = Environment.GetEnvironmentVariable("ORDERPRO_INVENTORY_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(server) || !IsLocal(server))
            {
                Assert.Skip("ORDERPRO_INVENTORY_TEST_SQLSERVER is not a local disposable server.");
                return null;
            }

            var builder = new SqlConnectionStringBuilder(server)
            {
                InitialCatalog = $"OrderPro_Inventory_Atomic_{Guid.NewGuid():N}"
            };
            var principal = new InventorySqlReadPrincipal(server, builder.InitialCatalog);
            await principal.CreateAsync(TestContext.Current.CancellationToken);
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:WriteDatabase"] = builder.ConnectionString,
                ["ConnectionStrings:ReadDatabase"] = principal.ConnectionString
            }).Build();
            ServiceProvider provider = new ServiceCollection()
                .AddLogging()
                .AddSingleton<InsertOutboxMessagesInterceptor>()
                .AddSingleton<IDateTimeProvider, FixedClock>()
                .AddSingleton<IEventBus, NoExternalBus>()
                .AddInventoryModule(configuration)
                .BuildServiceProvider();
            AsyncServiceScope scope = provider.CreateAsyncScope();
            InventoryDbContext context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            await context.Database.EnsureCreatedAsync();
            await principal.GrantAsync(TestContext.Current.CancellationToken);
            await ApplyProceduresAsync(builder.ConnectionString);

            var branchId = Guid.NewGuid();
            var productId = Guid.NewGuid();
            Warehouse warehouse = Warehouse.Create("Distributor warehouse", "DIST", branchId).Value;
            Assert.True(warehouse.SetDistributorManaged(true).IsSuccess);
            Stock stock = Stock.Create(productId, warehouse.Id, onHand, 0m, DateTime.UtcNow).Value;
            context.Add(warehouse);
            context.Add(stock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            context.ChangeTracker.Clear();
            return new Harness(provider, principal, scope, context, builder.ConnectionString, branchId, productId, stock.Id);
        }

        public async Task ReserveAsync(Guid orderId, Guid vendorOrderId, Guid lineId, int quantity)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
            await ExecuteReserveAsync(connection, transaction, orderId, vendorOrderId, lineId, quantity);
            await transaction.CommitAsync();
        }

        public async Task<bool> TryReserveAsync(Guid orderId, Guid vendorOrderId, Guid lineId, int quantity)
        {
            try
            {
                await ReserveAsync(orderId, vendorOrderId, lineId, quantity);
                return true;
            }
            catch (SqlException exception) when (exception.Number is 51008 or 1205)
            {
                return false;
            }
        }

        public async Task ApplySnapshotAsync(
            Guid batchId,
            long sequence,
            decimal freeQuantity,
            Guid vendorOrderId,
            string result,
            bool included,
            string? invoiceId,
            DateTime captured)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = "inventory.usp_ApplyDistributorStockSnapshot";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@BatchId", batchId));
            command.Parameters.Add(new SqlParameter("@VendorBranchId", branchId));
            command.Parameters.Add(new SqlParameter("@SourceSequence", sequence));
            command.Parameters.Add(new SqlParameter("@SourceCapturedAtUtc", captured));
            command.Parameters.Add(new SqlParameter("@IsFullSnapshot", true));
            command.Parameters.Add(new SqlParameter("@StockJson", $"[{{\"productId\":\"{productId:D}\",\"freeQuantity\":{freeQuantity}}}]"));
            string invoice = invoiceId is null ? "null" : $"\"{invoiceId}\"";
            command.Parameters.Add(new SqlParameter(
                "@OrderResultsJson",
                $"[{{\"vendorOrderId\":\"{vendorOrderId:D}\",\"result\":\"{result}\",\"externalInvoiceId\":{invoice},\"includedInStockSnapshot\":{(included ? "true" : "false")},\"sourceSequence\":{sequence}}}]"));
            command.Parameters.Add(new SqlParameter("@ExpectedStockCount", 1));
            await command.ExecuteNonQueryAsync();
        }

        public async Task<(decimal Reserved, decimal Distributor, decimal Available)> ReadStockAsync()
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT ReservedQuantity, DistributorReservedQuantity,
                       CASE WHEN OnHandQuantity - ReservedQuantity - QuarantinedQuantity < 0
                            THEN 0
                            ELSE OnHandQuantity - ReservedQuantity - QuarantinedQuantity
                       END
                FROM inventory.Stocks
                WHERE Id = @Id
                """;
            command.Parameters.Add(new SqlParameter("@Id", stockId));
            await using SqlDataReader reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            return (reader.GetDecimal(0), reader.GetDecimal(1), reader.GetDecimal(2));
        }

        public async Task<int> ReservationCountAsync(Guid orderId)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM inventory.DistributorOrderReservations WHERE OrderId = @OrderId";
            command.Parameters.Add(new SqlParameter("@OrderId", orderId));
            return (int)(await command.ExecuteScalarAsync() ?? 0);
        }

        public async Task<int> ActiveReservationCountAsync()
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM inventory.DistributorOrderReservations WHERE ReservationState = 0";
            return (int)(await command.ExecuteScalarAsync() ?? 0);
        }

        public async ValueTask DisposeAsync()
        {
            await context.Database.EnsureDeletedAsync();
            await scope.DisposeAsync();
            await provider.DisposeAsync();
            await principal.DisposeAsync();
        }

        private async Task ExecuteReserveAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            Guid orderId,
            Guid vendorOrderId,
            Guid lineId,
            int quantity)
        {
            await using SqlCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "inventory.usp_ReserveDistributorOrderStock";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@OrderId", orderId));
            command.Parameters.Add(new SqlParameter("@CustomerId", Guid.NewGuid()));
            command.Parameters.Add(new SqlParameter("@StoreId", Guid.NewGuid()));
            string json =
                $"[{{\"vendorOrderId\":\"{vendorOrderId:D}\",\"vendorId\":\"{Guid.NewGuid():D}\",\"vendorBranchId\":\"{branchId:D}\",\"orderLineId\":\"{lineId:D}\",\"productId\":\"{productId:D}\",\"vendorProductId\":\"{vendorProductId:D}\",\"quantity\":{quantity},\"isGift\":false}}]";
            command.Parameters.Add(new SqlParameter("@LinesJson", json));
            command.Parameters.Add(new SqlParameter("@OccurredAtUtc", DateTime.UtcNow));
            await command.ExecuteNonQueryAsync();
        }

        private static async Task ApplyProceduresAsync(string connectionString)
        {
            System.Reflection.Assembly assembly = typeof(InventoryDbContext).Assembly;
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            foreach (string name in assembly.GetManifestResourceNames().Where(item => item.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)))
            {
                await using Stream stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                string sql = await reader.ReadToEndAsync();
                await using SqlCommand command = connection.CreateCommand();
#pragma warning disable CA2100
                command.CommandText = sql;
#pragma warning restore CA2100
                await command.ExecuteNonQueryAsync();
            }
        }

        private sealed class FixedClock : IDateTimeProvider
        {
            public DateTime UtcNow { get; } = new(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc);
            public DateTime Now => UtcNow;
        }

        private sealed class NoExternalBus : IEventBus
        {
            public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
                where T : IIntegrationEvent => Task.CompletedTask;
        }

        private static bool IsLocal(string server)
        {
            var builder = new SqlConnectionStringBuilder(server);
            string dataSource = builder.DataSource;
            return dataSource.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                || dataSource.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase);
        }
    }
}
