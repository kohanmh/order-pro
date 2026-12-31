using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Routing;

internal static class TransitionRouteExecutor
{
    public static Task<Result<DeliveryRouteResponse>> ExecuteAsync(
        IDeliveryRouteCommandRepository routes,
        IRouteStopCommandRepository stops,
        IBusinessIdempotency<OrderingWriteModule> operations,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        Guid routeId,
        Guid actorId,
        bool administrator,
        string? action,
        string? rowVersion,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        string normalized = (action ?? string.Empty).Trim().ToLowerInvariant();
        return unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                Result<string> key = RoutingOperationGuard.NormalizeKey(idempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<DeliveryRouteResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new { id = routeId, action = normalized });
                string operation = "route_" + normalized;
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    operation,
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<DeliveryRouteResponse>(decision.Error);
                }

                if (decision.ShouldReplay)
                {
                    return await LoadAsync(routes, stops, routeId, true, token);
                }

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        DeliveryRoute? route = await routes.GetByIdAsync(routeId, ct);
                        if (route is null)
                        {
                            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(routeId));
                        }

                        IReadOnlyList<RouteStop> routeStops = await stops.ListByRouteAsync(routeId, ct);
                        DateTime now = clock.UtcNow;
                        if (normalized == "dispatch" && route.Status == DeliveryRouteStatus.Dispatched)
                        {
                            claim(routeId);
                            return RoutingMaps.Route(route, routeStops, false);
                        }

                        Result version = RowVersionParser.EnsureMatch(route.RowVersion, rowVersion);
                        if (version.IsFailure)
                        {
                            return Result.Failure<DeliveryRouteResponse>(version.Error);
                        }

                        Result transitioned = normalized switch
                        {
                            "dispatch" => Dispatch(route, actorId, administrator, routeStops.Count, now),
                            "complete" => route.Complete(now, routeStops.All(x => x.Status != RouteStopStatus.Pending)),
                            "cancel" => route.Cancel(),
                            _ => Result.Failure(RoutingErrors.InvalidAction)
                        };
                        if (transitioned.IsFailure)
                        {
                            return Result.Failure<DeliveryRouteResponse>(transitioned.Error);
                        }

                        claim(routeId);
                        return RoutingMaps.Route(route, routeStops, false);
                    },
                    (replayId, ct) => LoadAsync(routes, stops, routeId, true, ct), token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
    }

    private static Result Dispatch(
        DeliveryRoute route,
        Guid actorId,
        bool administrator,
        int stopCount,
        DateTime now)
    {
        Result allowed = RouteAssignmentPolicy.EnsureCanDispatch(route, actorId, administrator, stopCount);
        return allowed.IsFailure ? allowed : route.Dispatch(now);
    }

    private static async Task<Result<DeliveryRouteResponse>> LoadAsync(
        IDeliveryRouteCommandRepository routes,
        IRouteStopCommandRepository stops,
        Guid routeId,
        bool replayed,
        CancellationToken cancellationToken)
    {
        DeliveryRoute? route = await routes.GetByIdAsync(routeId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(routeId));
        }

        IReadOnlyList<RouteStop> routeStops = await stops.ListByRouteAsync(routeId, cancellationToken);
        return RoutingMaps.Route(route, routeStops, replayed);
    }
}
