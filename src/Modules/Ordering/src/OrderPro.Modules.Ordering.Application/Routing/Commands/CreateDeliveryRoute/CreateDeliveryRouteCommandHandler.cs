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

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliveryRoute;

internal sealed class CreateDeliveryRouteCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IOrderCommandRepository orders,
    IVendorOrderCommandRepository vendorOrders,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CreateDeliveryRouteCommand, DeliveryRouteResponse>
{
    public Task<Result<DeliveryRouteResponse>> Handle(
        CreateDeliveryRouteCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(
            async token =>
            {
                IReadOnlyList<RouteStopRequest> requestedStops = request.Stops ?? [];
                if (requestedStops.Count > 500
                    || requestedStops.Any(x => x.OrderId == Guid.Empty)
                    || requestedStops.Select(x => x.OrderId).Distinct().Count() != requestedStops.Count)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.InvalidStops);
                }

                (Guid OrderId, int Sequence)[] normalized = requestedStops
                    .Select((x, index) => (x.OrderId, Sequence: x.Sequence ?? index + 1))
                    .ToArray();
                if (normalized.Any(x => x.Sequence <= 0)
                    || normalized.Select(x => x.Sequence).Distinct().Count() != normalized.Length)
                {
                    return Result.Failure<DeliveryRouteResponse>(RoutingErrors.InvalidSequences);
                }

                Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
                if (key.IsFailure)
                {
                    return Result.Failure<DeliveryRouteResponse>(key.Error);
                }

                string fingerprint = IdempotencyFingerprint.Compute(new
                {
                    Number = request.RouteNumber.Trim().ToUpperInvariant(),
                    request.VendorBranchId,
                    request.ServiceDate,
                    request.DriverId,
                    Vehicle = (request.VehicleNumber ?? string.Empty).Trim(),
                    Stops = normalized.OrderBy(x => x.Sequence)
                });
                IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
                    operations,
                    "create_route",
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

                return await OrderingIdempotency.ExecuteWithinTransactionAsync(
                    operations, decision, async (claim, ct) =>
                    {
                        Result<DeliveryRoute> created = DeliveryRoute.Create(
                            request.RouteNumber,
                            request.VendorBranchId,
                            request.ServiceDate,
                            request.DriverId,
                            request.VehicleNumber ?? string.Empty,
                            clock.UtcNow);
                        if (created.IsFailure)
                        {
                            return Result.Failure<DeliveryRouteResponse>(created.Error);
                        }

                        if (await routes.ExistsByRouteNumberAsync(created.Value.RouteNumber, ct))
                        {
                            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNumberAlreadyExists);
                        }

                        List<RouteStop> routeStops = [];
                        foreach ((Guid orderId, int sequence) in normalized)
                        {
                            Result<Order> order = await RouteOrderLoader.LoadAsync(
                                orders,
                                vendorOrders,
                                orderId,
                                created.Value.VendorBranchId,
                                ct);
                            if (order.IsFailure)
                            {
                                return Result.Failure<DeliveryRouteResponse>(order.Error);
                            }

                            RouteStop? existing = await stops.GetByOrderIdAsync(order.Value.Id, ct);
                            if (existing is not null)
                            {
                                return Result.Failure<DeliveryRouteResponse>(
                                    await AlreadyAssignedAsync(existing, created.Value.Id, ct));
                            }

                            Result<RouteStop> stop = RouteAssignmentPolicy.CreateStop(created.Value.Id, sequence, order.Value);
                            if (stop.IsFailure)
                            {
                                return Result.Failure<DeliveryRouteResponse>(stop.Error);
                            }

                            stops.Add(stop.Value);
                            routeStops.Add(stop.Value);
                        }

                        routes.Add(created.Value);
                        claim(created.Value.Id);
                        return RoutingMaps.Route(created.Value, routeStops, false);
                    },
                    async (replayId, ct) =>
                    {
                        return await LoadRouteAsync(replayId, true, ct);
                    }, token);
            },
            RoutingErrors.ConcurrencyConflict,
            RoutingErrors.Conflict,
            cancellationToken);

    private async Task<Result<DeliveryRouteResponse>> LoadRouteAsync(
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

    private async Task<Error> AlreadyAssignedAsync(
        RouteStop existing,
        Guid requestedRouteId,
        CancellationToken cancellationToken)
    {
        if (RouteAssignmentPolicy.IsSameRoute(existing.RouteId, requestedRouteId))
        {
            return RoutingErrors.OrderAlreadyOnRoute;
        }

        DeliveryRoute? route = await routes.GetByIdAsync(existing.RouteId, cancellationToken);
        return route is null
            ? RoutingErrors.OrderAlreadyOnRoute
            : RoutingErrors.OrderAlreadyOnRouteNumber(route.RouteNumber);
    }
}
