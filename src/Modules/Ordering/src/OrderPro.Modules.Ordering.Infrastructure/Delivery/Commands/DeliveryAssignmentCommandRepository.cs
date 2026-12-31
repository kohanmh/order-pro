using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Delivery;

internal sealed class DeliveryAssignmentCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<DeliveryAssignment, Guid, OrderingDbContext>(context), IDeliveryAssignmentCommandRepository
{
    public override Task<DeliveryAssignment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeliveryAssignment>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DeliveryAssignment>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedOrderedAsync<DeliveryAssignment, DateTime>(x => x.DriverId == driverId, x => x.AssignedAtUtc, true, false, cancellationToken);

}
