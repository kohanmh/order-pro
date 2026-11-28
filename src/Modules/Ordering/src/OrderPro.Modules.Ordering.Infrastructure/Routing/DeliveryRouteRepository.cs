using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class DeliveryRouteRepository(OrderingDbContext context) : IDeliveryRouteRepository
{
    public Task<DeliveryRoute?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DeliveryRoutes.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DeliveryRoute>> ListAsync(
        DateOnly? serviceDate,
        Guid? driverId,
        DeliveryRouteStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<DeliveryRoute> query = context.DeliveryRoutes.AsNoTracking();
        if (serviceDate.HasValue)
        {
            query = query.Where(x => x.ServiceDate == serviceDate.Value);
        }

        if (driverId.HasValue)
        {
            query = query.Where(x => x.DriverId == driverId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        return await query.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DeliveryRoute>> ListByDriverAsync(
        Guid driverId,
        CancellationToken cancellationToken = default) =>
        await context.DeliveryRoutes.AsNoTracking()
            .Where(x => x.DriverId == driverId)
            .OrderByDescending(x => x.ServiceDate)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByRouteNumberAsync(string routeNumber, CancellationToken cancellationToken = default) =>
        context.DeliveryRoutes.AnyAsync(x => x.RouteNumber == routeNumber, cancellationToken);

    public void Insert(DeliveryRoute route) => context.DeliveryRoutes.Add(route);
}
