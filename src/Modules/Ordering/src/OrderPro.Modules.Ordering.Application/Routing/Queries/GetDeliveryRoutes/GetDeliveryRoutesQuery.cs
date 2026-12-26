namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;

public sealed record GetDeliveryRoutesQuery(
    DateOnly? ServiceDate,
    Guid? DriverId,
    string? Status,
    string AccessToken,
    string SearchTerm = "")
    : IQuery<IReadOnlyList<DeliveryRouteResponse>>;
