using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.DispatchDriverRoute;

public sealed record DispatchDriverRouteCommand(
    Guid RouteId,
    Guid DriverId,
    string RowVersion,
    string IdempotencyKey) : ICommand<DeliveryRouteResponse>;
