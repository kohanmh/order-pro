namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockMovementCommandRepository : IGenericCommandRepository<StockMovement, Guid>
{
    Task<StockMovement?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);
}
