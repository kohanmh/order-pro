using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRouteStop;

public sealed record GetDriverRouteStopQuery(Guid DriverId, Guid StopId) : IQuery<RouteStopResponse>;
