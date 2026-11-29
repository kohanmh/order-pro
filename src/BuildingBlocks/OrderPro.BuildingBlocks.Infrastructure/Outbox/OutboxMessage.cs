namespace OrderPro.BuildingBlocks.Infrastructure.Outbox;

public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    public string Type { get; init; } = null!;

    public string Content { get; init; } = null!;

    public DateTime OccurredOnUtc { get; init; }

    public DateTime? ProcessedOnUtc { get; init; }

    public string? Error { get; init; }

    public int AttemptCount { get; init; }

    public DateTime? LastAttemptAtUtc { get; init; }

    public DateTime? NextAttemptAtUtc { get; init; }

    public DateTime? DeadLetteredAtUtc { get; init; }
}
