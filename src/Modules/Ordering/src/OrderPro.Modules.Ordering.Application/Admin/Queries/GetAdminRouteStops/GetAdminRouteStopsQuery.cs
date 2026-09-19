using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStops;

public sealed record GetAdminRouteStopsQuery(Guid? RouteId) : IQuery<IReadOnlyList<AdminRouteStopResponse>>;
