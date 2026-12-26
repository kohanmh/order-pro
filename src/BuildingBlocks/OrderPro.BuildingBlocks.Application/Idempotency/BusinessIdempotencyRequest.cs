namespace OrderPro.BuildingBlocks.Application.Idempotency;

public sealed record BusinessIdempotencyRequest(
    IdempotencyIdentity Identity,
    string Fingerprint,
    IdempotencyIdentity? HistoricalIdentity = null,
    IReadOnlyList<string>? HistoricalFingerprints = null,
    Guid? RecordId = null);
