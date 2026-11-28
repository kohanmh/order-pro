

namespace OrderPro.Modules.Ordering.Application.Routing;

public sealed record DeliveryRoutePartyRef(Guid Id, string Name);

public sealed record DeliveryRouteResponse(
    Guid Id,
    string RouteNumber,
    DeliveryRoutePartyRef VendorBranch,
    DateOnly ServiceDate,
    DeliveryRoutePartyRef Driver,
    string VehicleNumber,
    string Status,
    DateTime? DispatchedAtUtc,
    DateTime? CompletedAtUtc,
    string RowVersion,
    bool Replayed,
    IReadOnlyList<RouteStopResponse> Stops);
