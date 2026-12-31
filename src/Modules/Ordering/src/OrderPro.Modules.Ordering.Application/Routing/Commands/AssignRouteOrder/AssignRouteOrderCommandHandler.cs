using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AssignRouteOrder;

internal sealed class AssignRouteOrderCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IOrderCommandRepository orders,
    IVendorOrderCommandRepository vendorOrders,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignRouteOrderCommand, RouteStopResponse>
{
    public Task<Result<RouteStopResponse>> Handle(
        AssignRouteOrderCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                if (request.OrderId == Guid.Empty || request.Sequence is <= 0)
                {
                    return Result.Failure<RouteStopResponse>(RoutingErrors.InvalidStopIdentity);
                }

                Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<RouteStopResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    routeId = request.RouteId,
                    request.OrderId,
                    request.Sequence
                });
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "assign_route_order",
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

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        DeliveryRoute? route = await routes.GetByIdAsync(request.RouteId, ct);
                        if (route is null)
                        {
                            return Result.Failure<RouteStopResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                        }

                        Result accepts = RouteAssignmentPolicy.EnsureRouteAcceptsOrders(route.Status);
                        if (accepts.IsFailure)
                        {
                            return Result.Failure<RouteStopResponse>(accepts.Error);
                        }

                        RouteStop? existing = await stops.GetByOrderIdAsync(request.OrderId, ct);
                        if (existing is not null)
                        {
                            if (!RouteAssignmentPolicy.IsSameRoute(existing.RouteId, route.Id))
                            {
                                DeliveryRoute? assigned = await routes.GetByIdAsync(existing.RouteId, ct);
                                return Result.Failure<RouteStopResponse>(
                                    assigned is null
                                        ? RoutingErrors.OrderAlreadyOnRoute
                                        : RoutingErrors.OrderAlreadyOnRouteNumber(assigned.RouteNumber));
                            }

                            claim(existing.Id);
                            return RoutingMaps.Stop(existing);
                        }

                        Result<Order> order = await RouteOrderLoader.LoadAsync(
                            orders,
                            vendorOrders,
                            request.OrderId,
                            route.VendorBranchId,
                            ct);
                        if (order.IsFailure)
                        {
                            return Result.Failure<RouteStopResponse>(order.Error);
                        }

                        IReadOnlyList<RouteStop> current = await stops.ListByRouteAsync(request.RouteId, ct);
                        Result<int> sequence = RouteAssignmentPolicy.NextSequence(
                            current.Select(x => x.Sequence),
                            request.Sequence);
                        if (sequence.IsFailure)
                        {
                            return Result.Failure<RouteStopResponse>(sequence.Error);
                        }

                        if (current.Any(x => x.Sequence == sequence.Value))
                        {
                            return Result.Failure<RouteStopResponse>(RoutingErrors.SequenceConflict);
                        }

                        Result<RouteStop> stop = RouteAssignmentPolicy.CreateStop(route.Id, sequence.Value, order.Value);
                        if (stop.IsFailure)
                        {
                            return Result.Failure<RouteStopResponse>(stop.Error);
                        }

                        stops.Add(stop.Value);
                        claim(stop.Value.Id);
                        return RoutingMaps.Stop(stop.Value);
                    },
                    async (replayId, ct) =>
                    {
                        RouteStop? replayed = await stops.GetOnRouteAsync(request.RouteId, replayId, ct);
                        return replayed is null
                            ? Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(replayId))
                            : RoutingMaps.Stop(replayed);
                    }, token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);
}
