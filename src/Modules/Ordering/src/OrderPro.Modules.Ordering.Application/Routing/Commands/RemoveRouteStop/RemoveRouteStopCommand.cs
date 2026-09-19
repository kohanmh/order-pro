using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.RemoveRouteStop;

public sealed record RemoveRouteStopCommand(
    Guid RouteId,
    Guid StopId,
    string IdempotencyKey) : ICommand<DeliveryRouteResponse>;
