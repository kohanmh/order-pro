namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments.DeliveryStatusHistories;

public interface IDeliveryStatusHistoryCommandRepository : IGenericCommandRepository<DeliveryStatusHistory, Guid>
{
    Task<DeliveryStatusHistory?> GetByOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default);

}
