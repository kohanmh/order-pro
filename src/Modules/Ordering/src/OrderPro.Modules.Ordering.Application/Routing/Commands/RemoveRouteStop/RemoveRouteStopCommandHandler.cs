using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.RemoveRouteStop;

internal sealed class RemoveRouteStopCommandHandler(
    IDeliveryRouteRepository routes,
    IRouteStopRepository stops,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<RemoveRouteStopCommand, DeliveryRouteResponse>
{
    public Task<Result<DeliveryRouteResponse>> Handle(
        RemoveRouteStopCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<DeliveryRouteResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    routeId = request.RouteId,
                    stopId = request.StopId
                });
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "remove_route_stop",
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<DeliveryRouteResponse>(decision.Error);
                }

                DeliveryRoute? route = await routes.GetAsync(request.RouteId, token);
                if (route is null)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                }

                if (decision.ShouldReplay)
                {
                    IReadOnlyList<RouteStop> replayedStops = await stops.ListByRouteAsync(request.RouteId, token);
                    return RoutingMaps.Route(route, replayedStops, true);
                }

                RouteStop? stop = await stops.GetOnRouteAsync(request.RouteId, request.StopId, token);
                if (stop is null)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.StopNotFound(request.StopId));
                }

                Result removable = RouteAssignmentPolicy.EnsureStopCanBeRemoved(route.Status, stop.Status);
                if (removable.IsFailure)
                {
                    return Result.Failure<DeliveryRouteResponse>(removable.Error);
                }

                stops.Remove(stop);
                operations.Insert(RoutingOperation.Create(
                    "remove_route_stop",
                    key.Value,
                    fingerprint,
                    route.Id,
                    clock.UtcNow));
                IReadOnlyList<RouteStop> remaining = await stops.ListByRouteAsync(request.RouteId, token);
                remaining = remaining.Where(x => x.Id != stop.Id).ToArray();
                return RoutingMaps.Route(route, remaining, false);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
