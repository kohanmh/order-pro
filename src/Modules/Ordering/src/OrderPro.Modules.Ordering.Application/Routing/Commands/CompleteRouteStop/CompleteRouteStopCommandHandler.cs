using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.CompleteRouteStop;

internal sealed class CompleteRouteStopCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CompleteRouteStopCommand, RouteStopResponse>
{
    public Task<Result<RouteStopResponse>> Handle(
        CompleteRouteStopCommand request,
        CancellationToken cancellationToken) =>
        CompleteRouteStopExecutor.ExecuteAsync(
            routes,
            stops,
            operations,
            unitOfWork,
            clock,
            request.RouteId,
            request.StopId,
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
