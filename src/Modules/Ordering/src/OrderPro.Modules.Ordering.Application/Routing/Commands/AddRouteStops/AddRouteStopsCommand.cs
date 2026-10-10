using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.AddRouteStops;

public sealed record AddRouteStopsCommand(Guid RouteId, Guid OrderId, int Sequence)
    : ICommand<RouteStopResponse>;
