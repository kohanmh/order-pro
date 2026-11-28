

namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;

public interface IDeliveryStatusHistoryRepository
{
    Task<DeliveryStatusHistory?> GetByOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default);

    void Insert(DeliveryStatusHistory history);
}
