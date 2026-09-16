using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AssignRouteOrder;

public sealed record AssignRouteOrderCommand(
    Guid RouteId,
    Guid OrderId,
    int? Sequence,
    string IdempotencyKey) : ICommand<RouteStopResponse>;
