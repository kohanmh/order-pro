using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Delivery;

internal sealed class DeliveryAssignmentRepository(OrderingDbContext context) : IDeliveryAssignmentRepository
{
    public Task<DeliveryAssignment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DeliveryAssignments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DeliveryAssignment>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default) =>
        await context.DeliveryAssignments.AsNoTracking()
            .Where(x => x.DriverId == driverId)
            .OrderByDescending(x => x.AssignedAtUtc)
            .ToListAsync(cancellationToken);

    public void Insert(DeliveryAssignment assignment) => context.DeliveryAssignments.Add(assignment);
}
