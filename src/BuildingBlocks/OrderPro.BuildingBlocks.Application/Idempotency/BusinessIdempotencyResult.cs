namespace OrderPro.BuildingBlocks.Application.Idempotency;

public enum BusinessIdempotencyStatus { Available, Reserved, Replay, Conflict, Incomplete }

public record BusinessIdempotencyResult(BusinessIdempotencyStatus Status, Guid? ResourceId = null, string? Payload = null)
{
    public int ResultVersion { get; init; } = IdempotencyCompletion.LegacyResourceVersion;
    public bool IsLegacyReplay { get; init; }
    public bool InvalidEvidence { get; init; }
    // SQL resolved an incomplete row to this transaction's tracked staged identity.
    // Only the bound batch may use it to find its own already validated completion.
    public IdempotencyIdentity? StagedIdentity { get; init; }
}
