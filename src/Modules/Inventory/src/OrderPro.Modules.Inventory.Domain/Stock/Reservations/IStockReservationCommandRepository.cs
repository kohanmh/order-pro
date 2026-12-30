namespace OrderPro.Modules.Inventory.Domain.Stock;

public interface IStockReservationCommandRepository : IGenericCommandRepository<StockReservation, Guid>
{
    Task<StockReservation?> GetByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockReservation>> GetActiveByOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockReservation>> GetCommittedByOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockReservation>> GetExpiredActiveAsync(DateTime utcNow, int limit, CancellationToken cancellationToken = default);
}
