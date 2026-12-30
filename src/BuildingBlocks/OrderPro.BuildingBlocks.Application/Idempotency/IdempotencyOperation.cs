namespace OrderPro.BuildingBlocks.Application.Idempotency;

// The module supplies operation identity and fingerprint compatibility; the executor builds the request.
// A tagged digest without previous candidates is valid (e.g. actor-bound Catalog policy).
public sealed record IdempotencyOperation(string Name, string Key, string Fingerprint,
    IReadOnlyList<string>? CompatibleFingerprints = null, IdempotencyIdentity? HistoricalIdentity = null,
    IReadOnlyList<string>? HistoricalFingerprints = null, Guid? RecordId = null)
{
    public IdempotencyOperation(string name, string key, VersionedBusinessFingerprint fingerprint,
        IdempotencyIdentity? historicalIdentity = null, IReadOnlyList<string>? historicalFingerprints = null, Guid? recordId = null)
        : this(name, key, fingerprint.Current, [fingerprint.Previous], historicalIdentity, historicalFingerprints, recordId)
    {
    }
}
