using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRoutes;

public sealed record GetDriverRoutesQuery(Guid DriverId, string AccessToken)
    : IQuery<IReadOnlyList<DeliveryRouteResponse>>;
