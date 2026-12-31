namespace OrderPro.Modules.Ordering.Domain.DeliveryAssignments;

public interface IDeliveryAssignmentCommandRepository : IGenericCommandRepository<DeliveryAssignment, Guid>
{
    Task<IReadOnlyList<DeliveryAssignment>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default);

}
