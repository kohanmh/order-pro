namespace OrderPro.Modules.Ordering.Domain.RouteStops;

public interface IRouteStopCommandRepository : IGenericCommandRepository<RouteStop, Guid>
{
    Task<RouteStop?> GetOnRouteAsync(Guid routeId, Guid stopId, CancellationToken cancellationToken = default);

    Task<RouteStop?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RouteStop>> ListByRouteAsync(Guid routeId, CancellationToken cancellationToken = default);

}
