

namespace OrderPro.Modules.Ordering.Application.Routing;

internal sealed record DeliveryRouteRow(
    Guid Id,
    string RouteNumber,
    Guid VendorBranchId,
    DateTime ServiceDate,
    Guid DriverId,
    string VehicleNumber,
    string Status,
    DateTime? DispatchedAtUtc,
    DateTime? CompletedAtUtc,
    byte[] RowVersion);
