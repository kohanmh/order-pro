using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Infrastructure.Database;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory;

internal sealed class InventoryLotRepository(CommandRepositoryContext<InventoryDbContext> session) : GenericCommandRepository<InventoryLot, Guid, InventoryDbContext>(session), IInventoryLotCommandRepository
{
    public override async Task<InventoryLot?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<InventoryLot>(x => x.Id == id, cancellationToken);

    public async Task<InventoryLot?> GetByIdentityAsync(
        Guid warehouseId,
        Guid productId,
        string lotNumber,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<InventoryLot>(
            x => x.WarehouseId == warehouseId && x.ProductId == productId && x.LotNumber == lotNumber,
            cancellationToken);

    public async Task<IReadOnlyList<InventoryLot>> GetSellableAsync(
        Guid productId,
        Guid warehouseId,
        DateOnly today,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(x => x.ProductId == productId
                && x.WarehouseId == warehouseId
                && x.Status == InventoryLotStatus.Active
                && (!x.ExpiresAt.HasValue || x.ExpiresAt >= today), cancellationToken);

    public async Task<IReadOnlyList<InventoryLot>> GetExpiredActiveAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default) =>
        await LoadOrderedWhereAsync(x => x.Status == InventoryLotStatus.Active
                && x.Quantity > 0
                && x.ExpiresAt.HasValue
                && x.ExpiresAt.Value < today, x => x.ExpiresAt, limit, cancellationToken);


    public void SetOriginalRowVersion(InventoryLot lot, byte[] rowVersion) =>
        SetOriginalValue(lot, x => x.RowVersion, rowVersion);
}
