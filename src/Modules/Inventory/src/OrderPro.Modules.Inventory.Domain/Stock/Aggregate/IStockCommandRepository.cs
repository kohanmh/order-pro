namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockCommandRepository : IGenericCommandRepository<Stock, Guid>
{
    Task<Stock?> GetByProductWarehouseAsync(Guid productId, Guid warehouseId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Stock stock, byte[] rowVersion);
}
