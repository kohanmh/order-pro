using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AddRouteStops;

internal sealed class AddRouteStopsCommandHandler(
    IDeliveryRouteRepository routes,
    IRouteStopRepository stops,
    IOrderRepository orders,
    IVendorOrderRepository vendorOrders,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AddRouteStopsCommand, DeliveryRouteResponse>
{
    public Task<Result<DeliveryRouteResponse>> Handle(
        AddRouteStopsCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                IReadOnlyList<RouteStopRequest> requestedStops = request.Stops ?? [];
                if (requestedStops.Count is 0 or > 500
                    || requestedStops.Any(x => x.OrderId == Guid.Empty)
                    || requestedStops.Select(x => x.OrderId).Distinct().Count() != requestedStops.Count)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.InvalidStops);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    request.RouteId,
                    Stops = requestedStops
                        .Select(x => new { x.OrderId, x.Sequence })
                        .OrderBy(x => x.Sequence ?? int.MaxValue)
                        .ThenBy(x => x.OrderId)
                });
                Result<string> key = RoutingOperationGuard.NormalizeKey(fingerprint);
                if (key.IsFailure)
                {
                    return Result.Failure<DeliveryRouteResponse>(key.Error);
                }

                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "add_route_stops",
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<DeliveryRouteResponse>(decision.Error);
                }

                if (decision.ShouldReplay)
                {
                    return await LoadRouteAsync(decision.ResourceId, true, token);
                }

                DeliveryRoute? route = await routes.GetAsync(request.RouteId, token);
                if (route is null)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                }

                Result accepts = RouteAssignmentPolicy.EnsureRouteAcceptsOrders(route.Status);
                if (accepts.IsFailure)
                {
                    return Result.Failure<DeliveryRouteResponse>(accepts.Error);
                }

                List<RouteStop> current = [.. await stops.ListByRouteAsync(request.RouteId, token)];
                HashSet<int> usedSequences = [.. current.Select(x => x.Sequence)];

                foreach (RouteStopRequest requested in requestedStops)
                {
                    RouteStop? existing = await stops.GetByOrderIdAsync(requested.OrderId, token);
                    if (existing is not null)
                    {
                        if (!RouteAssignmentPolicy.IsSameRoute(existing.RouteId, route.Id))
                        {
                            DeliveryRoute? assigned = await routes.GetAsync(existing.RouteId, token);
                            return Result.Failure<DeliveryRouteResponse>(
                                assigned is null
                                    ? RoutingErrors.OrderAlreadyOnRoute
                                    : RoutingErrors.OrderAlreadyOnRouteNumber(assigned.RouteNumber));
                        }

                        continue;
                    }

                    Result<int> sequence = RouteAssignmentPolicy.NextSequence(
                        usedSequences,
                        requested.Sequence is > 0 ? requested.Sequence : null);
                    if (sequence.IsFailure)
                    {
                        return Result.Failure<DeliveryRouteResponse>(sequence.Error);
                    }

                    if (!usedSequences.Add(sequence.Value))
                    {
                        return Result.Failure<DeliveryRouteResponse>(RoutingErrors.SequenceConflict);
                    }

                    Result<Order> order = await RouteOrderLoader.LoadAsync(
                        orders,
                        vendorOrders,
                        requested.OrderId,
                        route.VendorBranchId,
                        token);
                    if (order.IsFailure)
                    {
                        return Result.Failure<DeliveryRouteResponse>(order.Error);
                    }

                    Result<RouteStop> stop = RouteAssignmentPolicy.CreateStop(route.Id, sequence.Value, order.Value);
                    if (stop.IsFailure)
                    {
                        return Result.Failure<DeliveryRouteResponse>(stop.Error);
                    }

                    stops.Insert(stop.Value);
                    current.Add(stop.Value);
                }

                operations.Insert(RoutingOperation.Create(
                    "add_route_stops",
                    key.Value,
                    fingerprint,
                    route.Id,
                    clock.UtcNow));
                return RoutingMaps.Route(route, current, false);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);

    private async Task<Result<DeliveryRouteResponse>> LoadRouteAsync(
        Guid routeId,
        bool replayed,
        CancellationToken cancellationToken)
    {
        DeliveryRoute? route = await routes.GetAsync(routeId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(routeId));
        }

        IReadOnlyList<RouteStop> routeStops = await stops.ListByRouteAsync(routeId, cancellationToken);
        return RoutingMaps.Route(route, routeStops, replayed);
    }
}
