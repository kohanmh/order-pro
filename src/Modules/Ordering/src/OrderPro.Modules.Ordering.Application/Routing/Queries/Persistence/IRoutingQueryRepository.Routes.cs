using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;

internal partial interface IRoutingQueryRepository
{
    Task<IReadOnlyList<DeliveryRouteResponse>> LoadRoutesAsync(DateOnly? serviceDate, Guid? driverId, string? status, CancellationToken cancellationToken);
    Task<DeliveryRouteResponse?> LoadRouteAsync(Guid id, bool replayed, CancellationToken cancellationToken);
    Task<RouteStopRow?> LoadDriverStopAsync(Guid stopId, Guid driverId, CancellationToken cancellationToken);
}
