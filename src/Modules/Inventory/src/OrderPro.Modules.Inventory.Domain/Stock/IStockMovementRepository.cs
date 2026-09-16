namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockMovementRepository
{
    Task<StockMovement?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);
    void Insert(StockMovement movement);
}
