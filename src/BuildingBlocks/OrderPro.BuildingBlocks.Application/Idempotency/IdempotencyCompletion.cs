namespace OrderPro.BuildingBlocks.Application.Idempotency;

// ResultVersion is a response format/schema version, independent of the fingerprint version.
public sealed class IdempotencyCompletion
{
    public const int LegacyResourceVersion = 1;
    public const int NoResponseVersion = 2;
    public const int FirstSnapshotVersion = 3;
    public const int MaxPayloadLength = 2000; // existing IdempotencyRecords.Result column

    private IdempotencyCompletion(Guid? resourceId, DateTime completedUtc, string? payload, int resultVersion)
    {
        ResourceId = resourceId;
        CompletedUtc = completedUtc;
        Payload = payload;
        ResultVersion = resultVersion;
    }

    public Guid? ResourceId { get; }
    public DateTime CompletedUtc { get; }
    public string? Payload { get; }
    public int ResultVersion { get; }

    public static IdempotencyCompletion ForResource(Guid resourceId, DateTime completedUtc, string? legacyPayload = null)
    {
        if (resourceId == Guid.Empty)
        {
            throw new ArgumentException("A real resource ID is required.", nameof(resourceId));
        }
        if (legacyPayload?.Length > MaxPayloadLength)
        {
            throw new ArgumentOutOfRangeException(nameof(legacyPayload));
        }
        return new(resourceId, completedUtc, legacyPayload, LegacyResourceVersion);
    }

    public static IdempotencyCompletion WithoutResponse(DateTime completedUtc) => new(null, completedUtc, null, NoResponseVersion);

    internal static IdempotencyCompletion ForSnapshot(string payload, int version, DateTime completedUtc, Guid? resourceId)
    {
        if (version < FirstSnapshotVersion || string.IsNullOrWhiteSpace(payload) || payload.Length > MaxPayloadLength || resourceId == Guid.Empty)
        {
            throw new InvalidOperationException("Invalid or oversized idempotency response snapshot.");
        }
        return new(resourceId, completedUtc, payload, version);
    }

    // Unknown snapshot versions with evidence are not available for a new mutation; the typed reader rejects them.
    public static bool HasEvidence(Guid? resourceId, string? payload, int version) => version switch
    {
        LegacyResourceVersion => resourceId is Guid id && id != Guid.Empty,
        NoResponseVersion => resourceId is null && payload is null,
        >= FirstSnapshotVersion => resourceId != Guid.Empty && !string.IsNullOrWhiteSpace(payload) && payload.Length <= MaxPayloadLength,
        _ => false
    };
}
