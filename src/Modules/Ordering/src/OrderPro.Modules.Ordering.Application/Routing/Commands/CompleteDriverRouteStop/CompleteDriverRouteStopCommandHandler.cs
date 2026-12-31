using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteDriverRouteStop;

internal sealed class CompleteDriverRouteStopCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CompleteDriverRouteStopCommand, RouteStopResponse>
{
    public async Task<Result<RouteStopResponse>> Handle(
        CompleteDriverRouteStopCommand request,
        CancellationToken cancellationToken)
    {
        RouteStop? stop = await stops.GetByIdAsync(request.StopId, cancellationToken);
        if (stop is null)
        {
            return Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(request.StopId));
        }

        DeliveryRoute? route = await routes.GetByIdAsync(stop.RouteId, cancellationToken);
        if (route is null || route.DriverId != request.DriverId)
        {
            return Result.Failure<RouteStopResponse>(RoutingErrors.StopNotFound(request.StopId));
        }

        return await CompleteRouteStopExecutor.ExecuteAsync(
            routes,
            stops,
            operations,
            unitOfWork,
            clock,
            stop.RouteId,
            stop.Id,
            request.Action,
            request.ProofSignatureObjectKey,
            request.ProofPhotoObjectKey,
            request.Latitude,
            request.Longitude,
            request.FailureReason,
            request.RowVersion,
            request.IdempotencyKey,
            request.RecipientName,
            request.RecipientPhone,
            cancellationToken);
    }
}
