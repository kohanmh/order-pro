namespace OrderPro.Modules.Inventory.Domain.Lots;

public interface IInventoryLotCommandRepository : IGenericCommandRepository<InventoryLot, Guid>
{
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

    void SetOriginalRowVersion(InventoryLot lot, byte[] rowVersion);
}
