namespace OrderPro.Modules.Ordering.Application.Routing;

public sealed record DeliveryRouteResponse(
    Guid Id,
    string RouteNumber,
    Guid VendorBranchId,
    DateOnly ServiceDate,
    Guid DriverId,
    string VehicleNumber,
    string Status,
    DateTime? DispatchedAtUtc,
    DateTime? CompletedAtUtc,
    string RowVersion,
    bool Replayed,
    IReadOnlyList<RouteStopResponse> Stops);
