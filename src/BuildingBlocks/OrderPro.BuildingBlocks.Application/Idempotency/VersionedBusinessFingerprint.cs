namespace OrderPro.BuildingBlocks.Application.Idempotency;

// The current digest is used for new records; the previous digest is only an exact replay candidate.
public sealed record VersionedBusinessFingerprint(string Current, string Previous)
{
    public bool Matches(string persisted) =>
        BusinessIdempotencyFingerprint.MatchesExact(persisted, Current) || BusinessIdempotencyFingerprint.MatchesExact(persisted, Previous);

    public bool IsValid => BusinessIdempotencyFingerprint.IsVersion2(Current)
        && BusinessIdempotencyFingerprint.IsLegacyHexDigest(Previous);
}
