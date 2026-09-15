using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockMovementRepository(InventoryDbContext context) : IStockMovementRepository
{
    public async Task<StockMovement?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        await context.StockMovements.FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public void Insert(StockMovement movement) => context.StockMovements.Add(movement);
}
