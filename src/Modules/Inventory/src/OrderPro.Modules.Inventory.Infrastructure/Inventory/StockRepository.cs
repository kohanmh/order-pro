using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockRepository(InventoryDbContext context) : IStockRepository
{
    public async Task<Stock?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Stocks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Stock?> GetByProductWarehouseAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default) =>
        await context.Stocks.FirstOrDefaultAsync(
            x => x.ProductId == productId && x.WarehouseId == warehouseId,
            cancellationToken);

    public void Insert(Stock stock) => context.Stocks.Add(stock);

    public void SetOriginalRowVersion(Stock stock, byte[] rowVersion) =>
        context.Entry(stock).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
