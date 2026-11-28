using OrderPro.Modules.Ordering.Domain.RouteStops;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class RouteStopRepository(OrderingDbContext context) : IRouteStopRepository
{
    public Task<RouteStop?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.RouteStops.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<RouteStop?> GetOnRouteAsync(Guid routeId, Guid stopId, CancellationToken cancellationToken = default) =>
        context.RouteStops.FirstOrDefaultAsync(x => x.RouteId == routeId && x.Id == stopId, cancellationToken);

    public Task<RouteStop?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        context.RouteStops.FirstOrDefaultAsync(x => x.OrderId == orderId, cancellationToken);

    public async Task<IReadOnlyList<RouteStop>> ListByRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        await context.RouteStops
            .Where(x => x.RouteId == routeId)
            .OrderBy(x => x.Sequence)
            .ToListAsync(cancellationToken);

    public void Insert(RouteStop stop) => context.RouteStops.Add(stop);

    public void Remove(RouteStop stop) => context.RouteStops.Remove(stop);
}
