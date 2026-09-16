using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.TransitionDeliveryRoute;

public sealed record TransitionDeliveryRouteCommand(
    Guid RouteId,
    Guid ActorId,
    string Action,
    string RowVersion,
    string IdempotencyKey) : ICommand<DeliveryRouteResponse>;
