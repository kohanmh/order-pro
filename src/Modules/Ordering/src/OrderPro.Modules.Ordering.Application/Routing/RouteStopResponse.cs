

namespace OrderPro.Modules.Ordering.Application.Routing;

public sealed record RouteStopResponse(
    Guid Id,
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
    string RowVersion);
