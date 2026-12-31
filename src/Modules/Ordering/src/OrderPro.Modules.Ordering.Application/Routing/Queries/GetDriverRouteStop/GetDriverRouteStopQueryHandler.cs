using OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRouteStop;

internal sealed class GetDriverRouteStopQueryHandler(IRoutingQueryRepository repository)
    : IQueryHandler<GetDriverRouteStopQuery, RouteStopResponse>
{
    public async Task<Result<RouteStopResponse>> Handle(
        GetDriverRouteStopQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RouteStopRow? stop = await repository.LoadDriverStopAsync(request.StopId, request.DriverId, cancellationToken);
        return stop is null
            ? Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(request.StopId))
            : RoutingMaps.Stop(stop);
    }
}
