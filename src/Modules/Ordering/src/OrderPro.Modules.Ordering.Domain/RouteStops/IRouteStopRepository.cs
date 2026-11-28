

namespace OrderPro.Modules.Ordering.Domain.RouteStops;

public interface IRouteStopRepository
{
    Task<RouteStop?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RouteStop?> GetOnRouteAsync(Guid routeId, Guid stopId, CancellationToken cancellationToken = default);

    Task<RouteStop?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RouteStop>> ListByRouteAsync(Guid routeId, CancellationToken cancellationToken = default);

    void Insert(RouteStop stop);

    void Remove(RouteStop stop);
}
