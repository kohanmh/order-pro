using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.TransitionDeliveryRoute;

internal sealed class TransitionDeliveryRouteCommandHandler(
    IDeliveryRouteRepository routes,
    IRouteStopRepository stops,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<TransitionDeliveryRouteCommand, DeliveryRouteResponse>
{
    public Task<Result<DeliveryRouteResponse>> Handle(
        TransitionDeliveryRouteCommand request,
        CancellationToken cancellationToken) =>
        TransitionRouteExecutor.ExecuteAsync(
            routes,
            stops,
            operations,
            unitOfWork,
            clock,
            request.RouteId,
            request.ActorId,
            true,
            request.Action,
            request.RowVersion,
            request.IdempotencyKey,
            cancellationToken);
}
