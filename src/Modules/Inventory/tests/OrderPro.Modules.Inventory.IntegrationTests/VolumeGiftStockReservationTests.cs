using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderStock;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Bootstrapper;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.IntegrationTests;

public sealed class VolumeGiftStockReservationTests
{
    [Fact]
    public async Task Purchase_and_gift_share_stock_and_reservation_replay_and_release_are_safe()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_INVENTORY_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_INVENTORY_TEST_SQLSERVER is not set.");
        }

        CancellationToken ct = TestContext.Current.CancellationToken;
        var db = new SqlConnectionStringBuilder(server) { InitialCatalog = $"OrderPro_Inventory_Gift_{Guid.NewGuid():N}" };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:WriteDatabase"] = db.ConnectionString,
            ["ConnectionStrings:ReadDatabase"] = new SqlConnectionStringBuilder(db.ConnectionString) { UserID = "fixture_read", Password = "unused" }.ConnectionString
        }).Build();
        await using ServiceProvider provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<InsertOutboxMessagesInterceptor>()
            .AddSingleton<IDateTimeProvider, FixedClock>()
            .AddSingleton<IEventBus, NoExternalBus>()
            .AddMediatR(mediator => mediator.RegisterServicesFromAssembly(System.Reflection.Assembly.Load("OrderPro.Modules.Inventory.Application")))
            .AddInventoryModule(configuration)
            .BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        InventoryDbContext context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        try
        {
            await context.Database.EnsureCreatedAsync(ct);
            var branchId = Guid.NewGuid();
            var productId = Guid.NewGuid();
            Warehouse warehouse = Warehouse.Create("Branch warehouse", "BRANCH", branchId).Value;
            warehouse.SetDistributorManaged(true);
            Stock stock = Stock.Create(productId, warehouse.Id, 5m, 0m, DateTime.UtcNow).Value;
            context.AddRange(warehouse, stock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            var shortOrder = new ReserveOrderStockCommand(Guid.NewGuid(),
                [
                    new ReserveOrderStockItem(productId, 3, Guid.NewGuid(), branchId),
                    new ReserveOrderStockItem(productId, 3, Guid.NewGuid(), branchId)
                ]);
            Assert.True((await sender.Send(shortOrder, ct)).IsSuccess);
            Assert.Equal(0m, await context.Set<Stock>().Select(row => row.ReservedQuantity).SingleAsync(ct));
            Assert.Empty(await context.Set<StockReservation>().ToArrayAsync(ct));

            var accepted = new ReserveOrderStockCommand(Guid.NewGuid(),
                [
                    new ReserveOrderStockItem(productId, 3, Guid.NewGuid(), branchId),
                    new ReserveOrderStockItem(productId, 2, Guid.NewGuid(), branchId)
                ]);
            Assert.True((await sender.Send(accepted, ct)).IsSuccess);
            Assert.True((await sender.Send(accepted, ct)).IsSuccess);
            Assert.Equal(5m, await context.Set<Stock>().Select(row => row.ReservedQuantity).SingleAsync(ct));
            Assert.Equal(2, await context.Set<StockReservation>().CountAsync(ct));

            var release = new ReleaseOrderStockCommand(accepted.OrderId, [.. accepted.Items.Select(item => item.OrderItemId)]);
            Assert.True((await sender.Send(release, ct)).IsSuccess);
            Assert.True((await sender.Send(release, ct)).IsSuccess);
            Assert.Equal(0m, await context.Set<Stock>().Select(row => row.ReservedQuantity).SingleAsync(ct));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = new(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class NoExternalBus : IEventBus
    {
        public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
            where T : IIntegrationEvent => throw new NotSupportedException();
    }
}
