namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed class IdempotencyRecord
{
    public Guid Id { get; internal init; }
    public string OperationName { get; internal init; } = null!;
    public string ScopeKey { get; internal init; } = null!;
    public string IdempotencyKey { get; internal init; } = null!;
    public string Fingerprint { get; internal init; } = null!;
    public Guid? ResourceId { get; internal set; }
    public string? Result { get; internal set; }
    public int ResultVersion { get; internal set; }
    public DateTime CreatedAtUtc { get; internal init; }
    public DateTime? CompletedAtUtc { get; internal set; }
    public DateTime? ExpiresAtUtc { get; internal set; }
}
