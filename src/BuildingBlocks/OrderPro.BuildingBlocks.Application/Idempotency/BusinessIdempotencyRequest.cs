namespace OrderPro.BuildingBlocks.Application.Idempotency;

// A historical identity without accepted fingerprints still blocks reuse of an existing historical key.
public sealed record BusinessIdempotencyRequest(
    IdempotencyIdentity Identity,
    string Fingerprint,
    IdempotencyIdentity? HistoricalIdentity = null,
    IReadOnlyList<string>? HistoricalFingerprints = null,
    Guid? RecordId = null,
    // Exact replay candidates on the SAME identity; never used when inserting new records.
    IReadOnlyList<string>? CompatibleFingerprints = null);
