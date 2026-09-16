using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.IntegrationTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void ModelContainsOwnedSchemaWithoutInboxOutbox()
    {
        using InventoryDbContext context = CreateContext();

        Assert.Equal("inventory", context.Model.GetDefaultSchema());
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Inventory.Domain.Stock.OutboxRecord"));
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Inventory.Domain.Stock.InboxRecord"));
        Assert.NotNull(context.Model.FindEntityType(typeof(Warehouse)));
        IEntityType stock = context.Model.FindEntityType(typeof(Stock))!;
        Assert.NotNull(stock);
        Assert.Contains(
            stock.GetIndexes(),
            x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(["ProductId", "WarehouseId"]));
        Assert.True(stock.FindProperty(nameof(Stock.RowVersion))!.IsConcurrencyToken);
        Assert.Null(stock.FindProperty("TenantId"));

        IEntityType reservation = context.Model.FindEntityType(typeof(StockReservation))!;
        Assert.Contains(
            reservation.GetIndexes(),
            x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(["IdempotencyKey"]));
        Assert.True(reservation.FindProperty(nameof(StockReservation.RowVersion))!.IsConcurrencyToken);
        Assert.NotNull(context.Model.FindEntityType(typeof(StockMovement)));

        IEntityType lot = context.Model.FindEntityType(typeof(InventoryLot))!;
        Assert.NotNull(lot);
        Assert.True(lot.FindProperty(nameof(InventoryLot.RowVersion))!.IsConcurrencyToken);
        Assert.Contains(
            lot.GetIndexes(),
            x => x.IsUnique && x.Properties.Select(p => p.Name)
                .SequenceEqual(["WarehouseId", "ProductId", "LotNumber"]));
        Assert.True(context.Model.FindEntityType(typeof(PurchaseReceipt))!
            .FindProperty(nameof(PurchaseReceipt.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(StockTransfer))!
            .FindProperty(nameof(StockTransfer.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(CycleCount))!
            .FindProperty(nameof(CycleCount.RowVersion))!.IsConcurrencyToken);
        Assert.Contains(
            context.Model.FindEntityType(typeof(InventoryOperation))!.GetIndexes(),
            x => x.IsUnique);
        Assert.NotNull(context.Model.FindEntityType(typeof(RouteReturnReceipt)));
        Assert.All(
            new[] { typeof(Stock), typeof(StockReservation), typeof(InventoryLot), typeof(Warehouse) },
            type => Assert.Null(context.Model.FindEntityType(type)!.FindProperty("TenantId")));
    }

    [Fact]
    public void KardexAndIdempotencyEvidenceRejectMutationBeforeDatabaseIo()
    {
        using InventoryDbContext context = CreateContext();
        DateTime now = DateTime.UtcNow;
        Stock stock = Stock.Create(Guid.NewGuid(), Guid.NewGuid(), 10, 0, now).Value;
        StockMovement movement = StockMovement.Create(stock, 1, "receipt", "receipt:1", Guid.NewGuid(), now).Value;
        context.Attach(movement);
        context.Entry(movement).State = EntityState.Deleted;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        context.Entry(movement).State = EntityState.Unchanged;
        InventoryOperation operation = InventoryOperation.Create(
            "receive",
            "key",
            new string('a', 64),
            Guid.NewGuid(),
            now).Value;
        context.Attach(operation);
        context.Entry(operation).State = EntityState.Modified;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    internal static InventoryDbContext CreateContext()
    {
        DbContextOptions<InventoryDbContext> options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        return new InventoryDbContext(options);
    }
}
