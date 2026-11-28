

namespace OrderPro.Modules.Ordering.Application.Routing;

internal sealed record RouteStopRow(
    Guid Id,
    Guid RouteId,
    Guid OrderId,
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
    byte[] RowVersion);
