using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipmentsFromRoute;

internal sealed class CreateShipmentsFromRouteCommandHandler(
    IDeliveryRouteRepository routes,
    IRouteStopRepository stops,
    IShipmentRepository shipments,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateShipmentsFromRouteCommand, CreateShipmentsFromRouteResponse>
{
    public async Task<Result<CreateShipmentsFromRouteResponse>> Handle(
        CreateShipmentsFromRouteCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "create_shipments_from_route",
            request.IdempotencyKey,
            request,
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<CreateShipmentsFromRouteResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return new CreateShipmentsFromRouteResponse(0, 0, 0, []);
        }

        DeliveryRoute? route = await routes.GetAsync(request.RouteId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<CreateShipmentsFromRouteResponse>(RoutingErrors.RouteNotFound(request.RouteId));
        }

        IReadOnlyList<RouteStop> routeStops = await stops.ListByRouteAsync(request.RouteId, cancellationToken);
        IReadOnlyList<Shipment> existing = await shipments.ListByRouteStopIdsAsync(
            routeStops.Select(x => x.Id).ToArray(),
            cancellationToken);
        var shippedStops = existing.Select(x => x.RouteStopId ?? Guid.Empty).ToHashSet();

        var lines = new List<CreateShipmentsFromRouteLine>();
        int created = 0, skipped = 0, failed = 0;
        DateTime now = dateTimeProvider.UtcNow;
        foreach (RouteStop stop in routeStops.OrderBy(x => x.Sequence))
        {
            if (shippedStops.Contains(stop.Id))
            {
                skipped++;
                lines.Add(new CreateShipmentsFromRouteLine(stop.OrderId, stop.Id, "skipped", null));
                continue;
            }

            Result<Shipment> createdShipment = Shipment.Create(
                $"R{route.RouteNumber}-{stop.Sequence:D3}",
                stop.OrderId,
                stop.Id,
                request.WarehouseId,
                string.IsNullOrWhiteSpace(request.WarehouseCode) ? "ROUTE" : request.WarehouseCode,
                request.ActorId,
                now);
            if (createdShipment.IsFailure)
            {
                failed++;
                lines.Add(new CreateShipmentsFromRouteLine(stop.OrderId, stop.Id, "failed", createdShipment.Error.Description));
                continue;
            }

            shipments.Insert(createdShipment.Value);
            created++;
            lines.Add(new CreateShipmentsFromRouteLine(stop.OrderId, stop.Id, "created", null));
        }

        OrderingIdempotency.Claim(operations, evaluated.Value, "create_shipments_from_route", request.RouteId, now);
        Result saved = await unitOfWork.SaveAsync(
            ShipmentErrors.ConcurrencyConflict,
            ShipmentErrors.Conflict,
            cancellationToken);
        return saved.IsFailure
            ? Result.Failure<CreateShipmentsFromRouteResponse>(saved.Error)
            : new CreateShipmentsFromRouteResponse(created, skipped, failed, lines);
    }
}
