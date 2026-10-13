using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Commands.ReorderRouteStops;

public sealed record ReorderRouteStopLine(Guid StopId, int Sequence);

public sealed record ReorderRouteStopsCommand(
    Guid RouteId,
    string RowVersion,
    string IdempotencyKey,
    string AccessToken,
    IReadOnlyList<ReorderRouteStopLine> Stops) : ICommand<DeliveryRouteResponse>;
