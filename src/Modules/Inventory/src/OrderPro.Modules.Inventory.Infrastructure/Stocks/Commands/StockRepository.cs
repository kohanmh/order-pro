using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<Stock, Guid, InventoryDbContext>(session), IStockCommandRepository
{
    public override async Task<Stock?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<Stock>(x => x.Id == id, cancellationToken);

    public async Task<Stock?> GetByProductWarehouseAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<Stock>(
            x => x.ProductId == productId && x.WarehouseId == warehouseId,
            cancellationToken);


    public void SetOriginalRowVersion(Stock stock, byte[] rowVersion) =>
        SetOriginalValue(stock, x => x.RowVersion, rowVersion);
}
