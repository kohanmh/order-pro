using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.RemoveRouteStop;

internal sealed class RemoveRouteStopCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveRouteStopCommand, DeliveryRouteResponse>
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

                DeliveryRoute? route = await routes.GetByIdAsync(request.RouteId, token);
                if (route is null)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                }

                if (decision.ShouldReplay)
                {
                    IReadOnlyList<RouteStop> replayedStops = await stops.ListByRouteAsync(request.RouteId, token);
                    return RoutingMaps.Route(route, replayedStops, true);
                }

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        RouteStop? stop = await stops.GetOnRouteAsync(request.RouteId, request.StopId, ct);
                        if (stop is null)
                        {
                            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.StopNotFound(request.StopId));
                        }

                        Result removable = RouteAssignmentPolicy.EnsureStopCanBeRemoved(route.Status, stop.Status);
                        if (removable.IsFailure)
                        {
                            return Result.Failure<DeliveryRouteResponse>(removable.Error);
                        }

                        stops.Delete(stop);
                        claim(route.Id);
                        IReadOnlyList<RouteStop> remaining = await stops.ListByRouteAsync(request.RouteId, ct);
                        remaining = remaining.Where(x => x.Id != stop.Id).ToArray();
                        return RoutingMaps.Route(route, remaining, false);
                    },
                    async (replayId, ct) =>
                    {
                        IReadOnlyList<RouteStop> replayedStops = await stops.ListByRouteAsync(request.RouteId, ct);
                        return RoutingMaps.Route(route, replayedStops, true);
                    }, token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
