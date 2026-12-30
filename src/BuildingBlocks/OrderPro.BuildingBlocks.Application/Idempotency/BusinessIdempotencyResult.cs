namespace OrderPro.BuildingBlocks.Application.Idempotency;

public enum BusinessIdempotencyStatus { Available, Reserved, Replay, Conflict, Incomplete }

public record BusinessIdempotencyResult(BusinessIdempotencyStatus Status, Guid? ResourceId = null, string? Payload = null)
{
    public int ResultVersion { get; init; } = IdempotencyCompletion.LegacyResourceVersion;
    public bool IsLegacyReplay { get; init; }
    public bool InvalidEvidence { get; init; }
}
