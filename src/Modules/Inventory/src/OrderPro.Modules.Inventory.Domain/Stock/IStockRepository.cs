namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockRepository
{
    Task<Stock?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Stock?> GetByProductWarehouseAsync(Guid productId, Guid warehouseId, CancellationToken cancellationToken = default);
    void Insert(Stock stock);
    void SetOriginalRowVersion(Stock stock, byte[] rowVersion);
}
