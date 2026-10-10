using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Routing;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AddRouteStops;

internal sealed class AddRouteStopsCommandHandler(
    IDeliveryRouteRepository routes,
    IRouteStopRepository stops,
    IOrderRepository orders,
    IVendorOrderRepository vendorOrders,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AddRouteStopsCommand, RouteStopResponse>
{
    public Task<Result<RouteStopResponse>> Handle(
        AddRouteStopsCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                if (request.RouteId == Guid.Empty || request.OrderId == Guid.Empty || request.Sequence <= 0)
                {
                    return Result.Failure<RouteStopResponse>(RoutingErrors.InvalidStopIdentity);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    request.RouteId,
                    request.OrderId,
                    request.Sequence
                });
                Result<string> key = RoutingOperationGuard.NormalizeKey(fingerprint);
                if (key.IsFailure)
                {
                    return Result.Failure<RouteStopResponse>(key.Error);
                }

                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "add_route_stop",
                    key.Value,
                    fingerprint,
                    token);
                if (decision.Error is not null)
                {
                    return Result.Failure<RouteStopResponse>(decision.Error);
                }

                if (decision.ShouldReplay)
                {
                    RouteStop? replayed = await stops.GetOnRouteAsync(request.RouteId, decision.ResourceId, token);
                    return replayed is null
                        ? Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(decision.ResourceId))
                        : RoutingMaps.Stop(replayed);
                }

                DeliveryRoute? route = await routes.GetAsync(request.RouteId, token);
                if (route is null)
                {
                    return Result.Failure<RouteStopResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                }

                Result accepts = RouteAssignmentPolicy.EnsureRouteAcceptsOrders(route.Status);
                if (accepts.IsFailure)
                {
                    return Result.Failure<RouteStopResponse>(accepts.Error);
                }

                RouteStop? existing = await stops.GetByOrderIdAsync(request.OrderId, token);
                if (existing is not null)
                {
                    if (!RouteAssignmentPolicy.IsSameRoute(existing.RouteId, route.Id))
                    {
                        DeliveryRoute? assigned = await routes.GetAsync(existing.RouteId, token);
                        return Result.Failure<RouteStopResponse>(
                            assigned is null
                                ? RoutingErrors.OrderAlreadyOnRoute
                                : RoutingErrors.OrderAlreadyOnRouteNumber(assigned.RouteNumber));
                    }

                    operations.Insert(RoutingOperation.Create(
                        "add_route_stop",
                        key.Value,
                        fingerprint,
                        existing.Id,
                        clock.UtcNow));
                    return RoutingMaps.Stop(existing);
                }

                Result<Order> order = await RouteOrderLoader.LoadAsync(
                    orders,
                    vendorOrders,
                    request.OrderId,
                    route.VendorBranchId,
                    token);
                if (order.IsFailure)
                {
                    return Result.Failure<RouteStopResponse>(order.Error);
                }

                IReadOnlyList<RouteStop> current = await stops.ListByRouteAsync(request.RouteId, token);
                if (current.Any(x => x.Sequence == request.Sequence))
                {
                    return Result.Failure<RouteStopResponse>(RoutingErrors.SequenceConflict);
                }

                Result<RouteStop> stop = RouteAssignmentPolicy.CreateStop(route.Id, request.Sequence, order.Value);
                if (stop.IsFailure)
                {
                    return Result.Failure<RouteStopResponse>(stop.Error);
                }

                stops.Insert(stop.Value);
                operations.Insert(RoutingOperation.Create(
                    "add_route_stop",
                    key.Value,
                    fingerprint,
                    stop.Value.Id,
                    clock.UtcNow));
                return RoutingMaps.Stop(stop.Value);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
