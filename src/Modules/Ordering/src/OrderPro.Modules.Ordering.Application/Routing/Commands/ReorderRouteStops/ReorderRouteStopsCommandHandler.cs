using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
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
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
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

        Result<Guid> receipt = await unitOfWork.ExecuteSerializableAsync(
            token => operations.ExecuteAsync(evaluated.Value.Definition ?? throw new InvalidOperationException("Missing shared receipt definition."), async ct =>
            {
                DeliveryRoute? route = await routes.GetByIdAsync(request.RouteId, ct);
                    if (route is null)
                    {
                        return Result.Failure<Guid>(RoutingErrors.RouteNotFound(request.RouteId));
                    }

                    if (route.Status != DeliveryRouteStatus.Planned)
                    {
                        return Result.Failure<Guid>(RoutingErrors.RouteNotPlanned);
                    }

                    Result version = RowVersionParser.EnsureMatch(route.RowVersion, request.RowVersion);
                    if (version.IsFailure)
                    {
                        return Result.Failure<Guid>(version.Error);
                    }

                    IReadOnlyList<RouteStop> existing = await stops.ListByRouteAsync(request.RouteId, ct);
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
                            return Result.Failure<Guid>(sequenced.Error);
                        }
                    }
                return Result.Success(route.Id);
            }, token), RoutingErrors.ConcurrencyConflict, RoutingErrors.Conflict, cancellationToken);
        if (receipt.IsFailure)
        {
            return Result.Failure<DeliveryRouteResponse>(receipt.Error);
        }
        return await sender.Send(new GetDeliveryRouteQuery(request.RouteId, request.AccessToken), cancellationToken);
    }
}