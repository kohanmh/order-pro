namespace OrderPro.Modules.Ordering.Domain.Delivery;

public interface IDeliveryStatusHistoryRepository
{
    Task<DeliveryStatusHistory?> GetByOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default);

    void Insert(DeliveryStatusHistory history);
}
