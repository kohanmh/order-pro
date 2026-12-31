using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.DispatchDriverRoute;

internal sealed class DispatchDriverRouteCommandHandler(
    IDeliveryRouteCommandRepository routes,
    IRouteStopCommandRepository stops,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<DispatchDriverRouteCommand, DeliveryRouteResponse>
{
    public Task<Result<DeliveryRouteResponse>> Handle(
        DispatchDriverRouteCommand request,
        CancellationToken cancellationToken) =>
        TransitionRouteExecutor.ExecuteAsync(
            routes,
            stops,
            operations,
            unitOfWork,
            clock,
            request.RouteId,
            request.DriverId,
            false,
            "dispatch",
            request.RowVersion,
            request.IdempotencyKey,
            cancellationToken);
}
