using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Warehouses;

internal sealed class WarehouseRepository(InventoryDbContext context) : IWarehouseRepository
{
    public async Task<Warehouse?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Warehouses.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Warehouse?> GetFirstActiveAsync(CancellationToken cancellationToken = default) =>
        context.Warehouses
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Warehouse?> GetActiveByVendorBranchAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        context.Warehouses
            .Where(x => x.IsActive && x.VendorBranchId == vendorBranchId)
            .OrderBy(x => x.Code)
            .ThenBy(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Warehouses.AnyAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Warehouses.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<bool> HasOccupancyAsync(Guid warehouseId, CancellationToken cancellationToken = default)
    {
        if (await context.Stocks.AnyAsync(x => x.WarehouseId == warehouseId, cancellationToken))
        {
            return true;
        }

        if (await context.InventoryLots.AnyAsync(x => x.WarehouseId == warehouseId, cancellationToken))
        {
            return true;
        }

        return await context.StockMovements.AnyAsync(
            movement => context.Stocks.Any(stock => stock.Id == movement.StockId && stock.WarehouseId == warehouseId),
            cancellationToken);
    }

    public void Insert(Warehouse warehouse) => context.Warehouses.Add(warehouse);

    public void Delete(Warehouse warehouse) => context.Warehouses.Remove(warehouse);
}
