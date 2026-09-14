using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Infrastructure.Database;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<Warehouse> Warehouses { get; set; }
    internal DbSet<Stock> Stocks { get; set; }
    internal DbSet<StockReservation> StockReservations { get; set; }
    internal DbSet<StockReservationLotAllocation> StockReservationLotAllocations { get; set; }
    internal DbSet<StockMovement> StockMovements { get; set; }
    internal DbSet<InventoryLot> InventoryLots { get; set; }
    internal DbSet<PurchaseReceipt> PurchaseReceipts { get; set; }
    internal DbSet<PurchaseReceiptLine> PurchaseReceiptLines { get; set; }
    internal DbSet<StockTransfer> StockTransfers { get; set; }
    internal DbSet<StockTransferLine> StockTransferLines { get; set; }
    internal DbSet<CycleCount> CycleCounts { get; set; }
    internal DbSet<CycleCountLine> CycleCountLines { get; set; }
    internal DbSet<InventoryOperation> InventoryOperations { get; set; }
    internal DbSet<RouteReturnReceipt> RouteReturnReceipts { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnlyRecords();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureAppendOnlyRecords();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Inventory);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
    }

    private void EnsureAppendOnlyRecords()
    {
        if (ChangeTracker.Entries<StockMovement>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<InventoryOperation>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<RouteReturnReceipt>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Inventory ledger, operation and route-return records are append-only.");
        }
    }
}
