

namespace OrderPro.Modules.Ordering.Presentation.Driver;

internal sealed record DriverStopOutcomeRequest(
    string? ProofSignatureObjectKey,
    string? ProofPhotoObjectKey,
    decimal? Latitude,
    decimal? Longitude,
    string? FailureReason,
    string RowVersion,
    string IdempotencyKey,
    string? RecipientName = null,
    string? RecipientPhone = null);
