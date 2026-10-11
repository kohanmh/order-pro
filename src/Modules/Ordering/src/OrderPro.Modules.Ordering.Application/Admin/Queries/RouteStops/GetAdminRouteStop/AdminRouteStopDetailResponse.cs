using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStop;

public sealed record AdminRouteStopDriverRef(Guid Id, string Name);

public sealed record AdminRouteStopDetailRoute(
    Guid Id,
    string Name,
    DateOnly ServiceDate,
    AdminRouteStopDriverRef Driver,
    string VehicleNumber,
    string Status);

public sealed record AdminRouteStopDetailResponse(
    Guid Id,
    AdminRouteStopDetailRoute Route,
    AdminRouteStopOrderRef Order,
    int Sequence,
    string Status,
    string DeliveryAddressSnapshot,
    string RecipientName,
    string RecipientPhone,
    string? ProofSignatureObjectKey,
    string? ProofPhotoObjectKey,
    decimal? Latitude,
    decimal? Longitude,
    string FailureReason,
    DateTime? DeliveredAtUtc,
    string RowVersion);
