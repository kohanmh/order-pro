using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Warehouses;

internal sealed class WarehouseRepository(InventoryDbContext context) : IWarehouseRepository
{
    public async Task<Warehouse?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Warehouses.FindAsync([id], cancellationToken);

    public void Insert(Warehouse warehouse) => context.Warehouses.Add(warehouse);

    public void Delete(Warehouse warehouse) => context.Warehouses.Remove(warehouse);
}