using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class StockMovementRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<StockMovement, Guid, InventoryDbContext>(session), IStockMovementCommandRepository
{
    public async Task<StockMovement?> GetByIdempotencyKeyAsync(
        string key,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<StockMovement>(x => x.IdempotencyKey == key, cancellationToken);

}
