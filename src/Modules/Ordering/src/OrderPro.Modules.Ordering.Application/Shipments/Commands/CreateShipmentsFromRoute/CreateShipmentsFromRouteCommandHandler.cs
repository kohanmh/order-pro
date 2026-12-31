using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipmentsFromRoute;

internal sealed class CreateShipmentsFromRouteCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IShipmentCommandRepository shipments,
    IBusinessIdempotency<OrderingWriteModule> operations,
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
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                DeliveryRoute? route = await routes.GetByIdAsync(request.RouteId, ct);
                if (route is null)
                {
                    return Result.Failure<CreateShipmentsFromRouteResponse>(RoutingErrors.RouteNotFound(request.RouteId));
                }

                IReadOnlyList<RouteStop> routeStops = await stops.ListByRouteAsync(request.RouteId, ct);
                IReadOnlyList<Shipment> existing = await shipments.ListByRouteStopIdsAsync(
                    routeStops.Select(x => x.Id).ToArray(),
                    ct);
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

                    shipments.Add(createdShipment.Value);
                    created++;
                    lines.Add(new CreateShipmentsFromRouteLine(stop.OrderId, stop.Id, "created", null));
                }

                claim(request.RouteId);
                Result saved = await unitOfWork.SaveAsync(
                    ShipmentErrors.ConcurrencyConflict,
                    ShipmentErrors.Conflict,
                    ct);
                return saved.IsFailure
                    ? Result.Failure<CreateShipmentsFromRouteResponse>(saved.Error)
                    : new CreateShipmentsFromRouteResponse(created, skipped, failed, lines);
            },
            ReplayAsync, ShipmentErrors.ConcurrencyConflict, ShipmentErrors.Conflict, cancellationToken);

        static Task<Result<CreateShipmentsFromRouteResponse>> ReplayAsync(Guid replayId, CancellationToken ct) =>
            Task.FromResult<Result<CreateShipmentsFromRouteResponse>>(new CreateShipmentsFromRouteResponse(0, 0, 0, []));
    }
}
