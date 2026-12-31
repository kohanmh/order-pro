using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public interface IOrderCommandRepository : IGenericCommandRepository<Order, Guid>
{
    Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> ListOwnedAsync(
        Guid userId,
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision);

    Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken);
    Task<bool> MatchesOrderPriceAsync(Guid orderLineId, Guid productId, long unitPriceMinorUnits, CancellationToken cancellationToken);
    Task<Guid?> FindDiscountReservationAsync(Guid orderId, CancellationToken cancellationToken);
}
