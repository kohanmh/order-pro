using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.IntegrationTests;

public sealed class PersistenceModelTests
{
    [Fact]
    public void ModelContainsOwnedSchemaAndUnifiedMessaging()
    {
        using InventoryDbContext context = CreateContext();

        Assert.Equal("inventory", context.Model.GetDefaultSchema());
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Inventory.Domain.Stock.OutboxRecord"));
        Assert.Null(context.Model.FindEntityType("OrderPro.Modules.Inventory.Domain.Stock.InboxRecord"));
        Assert.NotNull(context.Model.FindEntityType(typeof(Warehouse)));
        IEntityType stock = context.Model.FindEntityType(typeof(Stock))!;
        Assert.NotNull(stock);
        Assert.DoesNotContain(stock.GetIndexes(), x => x.IsUnique);
        Assert.True(stock.FindProperty(nameof(Stock.RowVersion))!.IsConcurrencyToken);
        Assert.Null(stock.FindProperty("TenantId"));

        IEntityType reservation = context.Model.FindEntityType(typeof(StockReservation))!;
        Assert.DoesNotContain(reservation.GetIndexes(), x => x.IsUnique);
        Assert.True(reservation.FindProperty(nameof(StockReservation.RowVersion))!.IsConcurrencyToken);
        IEntityType movement = context.Model.FindEntityType(typeof(StockMovement))!;
        Assert.NotNull(movement);
        Assert.Equal(180, movement.FindProperty(nameof(StockMovement.IdempotencyKey))!.GetMaxLength());
        Assert.Equal(160, reservation.FindProperty(nameof(StockReservation.IdempotencyKey))!.GetMaxLength());

        IEntityType lot = context.Model.FindEntityType(typeof(InventoryLot))!;
        Assert.NotNull(lot);
        Assert.True(lot.FindProperty(nameof(InventoryLot.RowVersion))!.IsConcurrencyToken);
        Assert.DoesNotContain(lot.GetIndexes(), x => x.IsUnique);
        Assert.True(context.Model.FindEntityType(typeof(PurchaseReceipt))!
            .FindProperty(nameof(PurchaseReceipt.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(StockTransfer))!
            .FindProperty(nameof(StockTransfer.RowVersion))!.IsConcurrencyToken);
        Assert.True(context.Model.FindEntityType(typeof(CycleCount))!
            .FindProperty(nameof(CycleCount.RowVersion))!.IsConcurrencyToken);
        IEntityType receipt = context.Model.FindEntityType(typeof(IdempotencyRecord))!;
        Assert.Contains(receipt.GetIndexes(), x => x.IsUnique);
        Assert.Equal(160, receipt.FindProperty(nameof(IdempotencyRecord.IdempotencyKey))!.GetMaxLength());
        Assert.Equal(64, receipt.FindProperty(nameof(IdempotencyRecord.Fingerprint))!.GetMaxLength());
        Assert.DoesNotContain(context.Model.GetEntityTypes(), entity => entity.GetTableName() == "InventoryOperations");
        Assert.Contains(context.Model.GetEntityTypes(), entity => entity.GetTableName() == "InboxMessages");
        Assert.Contains(context.Model.GetEntityTypes(), entity => entity.GetTableName() == "OutboxMessages");
        Assert.DoesNotContain(context.Model.GetEntityTypes(), entity => entity.GetTableName() == "InboxMessageConsumers" || entity.GetTableName() == "OutboxMessageConsumers");
        Assert.NotNull(context.Model.FindEntityType(typeof(RouteReturnReceipt)));
        Assert.All(
            new[] { typeof(Stock), typeof(StockReservation), typeof(InventoryLot), typeof(Warehouse) },
            type => Assert.Null(context.Model.FindEntityType(type)!.FindProperty("TenantId")));
    }

    [Fact]
    public async Task KardexAndIdempotencyEvidenceRejectMutationBeforeDatabaseIo()
    {
        using InventoryDbContext context = CreateContext();
        DateTime now = DateTime.UtcNow;
        Stock stock = Stock.Create(Guid.NewGuid(), Guid.NewGuid(), 10, 0, now).Value;
        StockMovement movement = StockMovement.Create(stock, 1, "receipt", "receipt:1", Guid.NewGuid(), now).Value;
        context.Attach(movement);
        context.Entry(movement).State = EntityState.Deleted;
        var unit = new TestUnitOfWork(context);
        CancellationToken ct = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.SaveChangesAsync(ct));
        context.ChangeTracker.Clear();
        var operation = new IdempotencyRecord();
        context.Entry(operation).Property(row => row.Id).CurrentValue = Guid.NewGuid();
        context.Entry(operation).Property(row => row.CompletedAtUtc).CurrentValue = now;
        context.Attach(operation);
        context.Entry(operation).State = EntityState.Modified;
        await Assert.ThrowsAsync<InvalidOperationException>(() => unit.SaveChangesAsync(ct));
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    private sealed class TestUnitOfWork(InventoryDbContext db) : EfUnitOfWork<InventoryDbContext>(db);

    internal static InventoryDbContext CreateContext()
    {
        DbContextOptions<InventoryDbContext> options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        return new InventoryDbContext(options);
    }
}
