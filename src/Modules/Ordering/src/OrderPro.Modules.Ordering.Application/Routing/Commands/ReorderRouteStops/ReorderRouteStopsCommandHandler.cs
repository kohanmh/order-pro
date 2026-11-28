using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using MediatR;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.ReorderRouteStops;

internal sealed class ReorderRouteStopsCommandHandler(
    IDeliveryRouteRepository routes,
    IRouteStopRepository stops,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ISender sender) : ICommandHandler<ReorderRouteStopsCommand, DeliveryRouteResponse>
{
    public async Task<Result<DeliveryRouteResponse>> Handle(
        ReorderRouteStopsCommand request,
        CancellationToken cancellationToken)
    {
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "reorder_route_stops",
            request.IdempotencyKey,
            request,
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<DeliveryRouteResponse>(evaluated.Error);
        }

        if (evaluated.Value.ShouldReplay)
        {
            return await sender.Send(new GetDeliveryRouteQuery(request.RouteId, request.AccessToken), cancellationToken);
        }

        DeliveryRoute? route = await routes.GetAsync(request.RouteId, cancellationToken);
        if (route is null)
        {
            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotFound(request.RouteId));
        }

        if (route.Status != DeliveryRouteStatus.Planned)
        {
            return Result.Failure<DeliveryRouteResponse>(RoutingErrors.RouteNotPlanned);
        }

        Result version = RowVersionParser.EnsureMatch(route.RowVersion, request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<DeliveryRouteResponse>(version.Error);
        }

        IReadOnlyList<RouteStop> existing = await stops.ListByRouteAsync(request.RouteId, cancellationToken);
        foreach (ReorderRouteStopLine line in request.Stops ?? [])
        {
            RouteStop? stop = existing.FirstOrDefault(x => x.Id == line.StopId);
            if (stop is null)
            {
                continue;
            }

            Result sequenced = stop.SetSequence(line.Sequence);
            if (sequenced.IsFailure)
            {
                return Result.Failure<DeliveryRouteResponse>(sequenced.Error);
            }
        }

        OrderingIdempotency.Claim(operations, evaluated.Value, "reorder_route_stops", route.Id, dateTimeProvider.UtcNow);
        Result saved = await unitOfWork.SaveAsync(RoutingErrors.ConcurrencyConflict, RoutingErrors.Conflict, cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<DeliveryRouteResponse>(saved.Error);
        }

        return await sender.Send(new GetDeliveryRouteQuery(request.RouteId, request.AccessToken), cancellationToken);
    }
}
