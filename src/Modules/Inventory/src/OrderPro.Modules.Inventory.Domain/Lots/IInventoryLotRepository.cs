namespace OrderPro.Modules.Inventory.Domain.Lots;

public interface IInventoryLotRepository
{
    Task<InventoryLot?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InventoryLot?> GetByIdentityAsync(
        Guid warehouseId,
        Guid productId,
        string lotNumber,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InventoryLot>> GetSellableAsync(
        Guid productId,
        Guid warehouseId,
        DateOnly today,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InventoryLot>> GetExpiredActiveAsync(
        DateOnly today,
        int limit,
        CancellationToken cancellationToken = default);

    void Insert(InventoryLot lot);
    void SetOriginalRowVersion(InventoryLot lot, byte[] rowVersion);
}
