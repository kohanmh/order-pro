using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class InventoryLotRepository(InventoryDbContext context) : IInventoryLotRepository
{
    public async Task<InventoryLot?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.InventoryLots.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<InventoryLot?> GetByIdentityAsync(
        Guid warehouseId,
        Guid productId,
        string lotNumber,
        CancellationToken cancellationToken = default) =>
        await context.InventoryLots.FirstOrDefaultAsync(
            x => x.WarehouseId == warehouseId && x.ProductId == productId && x.LotNumber == lotNumber,
            cancellationToken);

    public async Task<IReadOnlyList<InventoryLot>> GetSellableAsync(
        Guid productId,
        Guid warehouseId,
        DateOnly today,
        CancellationToken cancellationToken = default) =>
        await context.InventoryLots
            .Where(x => x.ProductId == productId
                && x.WarehouseId == warehouseId
                && x.Status == InventoryLotStatus.Active
                && (!x.ExpiresAt.HasValue || x.ExpiresAt >= today))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InventoryLot>> GetExpiredActiveAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default) =>
        await context.InventoryLots
            .Where(x => x.Status == InventoryLotStatus.Active
                && x.Quantity > 0
                && x.ExpiresAt.HasValue
                && x.ExpiresAt.Value < today)
            .OrderBy(x => x.ExpiresAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void Insert(InventoryLot lot) => context.InventoryLots.Add(lot);

    public void SetOriginalRowVersion(InventoryLot lot, byte[] rowVersion) =>
        context.Entry(lot).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
