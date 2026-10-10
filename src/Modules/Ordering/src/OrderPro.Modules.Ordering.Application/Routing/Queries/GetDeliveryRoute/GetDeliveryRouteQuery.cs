using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;

public sealed record GetDeliveryRouteQuery(Guid Id, string AccessToken) : IQuery<DeliveryRouteResponse>;
