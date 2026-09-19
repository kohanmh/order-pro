namespace OrderPro.Modules.Ordering.Domain.Delivery;

public interface IDeliveryAssignmentRepository
{
    Task<DeliveryAssignment?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliveryAssignment>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default);

    void Insert(DeliveryAssignment assignment);
}
