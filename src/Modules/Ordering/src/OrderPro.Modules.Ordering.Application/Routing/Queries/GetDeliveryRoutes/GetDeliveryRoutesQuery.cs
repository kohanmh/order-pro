using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;

public sealed record GetDeliveryRoutesQuery(
    DateOnly? ServiceDate,
    Guid? DriverId,
    string? Status,
    string AccessToken)
    : IQuery<IReadOnlyList<DeliveryRouteResponse>>;
