using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Database;

public sealed class InventoryDbContext : ModuleDbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options)
    {
        SavingChanges += (_, _) => EnsureAppendOnlyRecords();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Inventory);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
        modelBuilder.ConfigureModuleMessaging(Schemas.Inventory, useCoveringInboxClaimIndex: true);
    }

    private void EnsureAppendOnlyRecords()
    {
        if (ChangeTracker.Entries<StockMovement>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<IdempotencyRecord>().Any(x => x.State == EntityState.Deleted
                || (x.State == EntityState.Modified && x.Property(row => row.CompletedAtUtc).OriginalValue is not null))
            || ChangeTracker.Entries<RouteReturnReceipt>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Inventory ledger, operation and route-return records are append-only.");
        }
    }
}
