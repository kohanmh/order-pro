

using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public interface IOrderRepository
{
    Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> ListOwnedAsync(
        Guid userId,
        Guid? customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(Order order);

    void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision);

    void Delete(Order order);
}