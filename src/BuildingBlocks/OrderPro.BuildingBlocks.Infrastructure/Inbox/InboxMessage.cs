namespace OrderPro.BuildingBlocks.Infrastructure.Inbox;

public sealed class InboxMessage
{
    public Guid Id { get; init; }

    public string Type { get; init; }

    public string Content { get; init; }

    public DateTime OccurredOnUtc { get; init; }

    public DateTime? ProcessedOnUtc { get; init; }

    public string? Error { get; init; }

    public int AttemptCount { get; init; }

    public DateTime? LastAttemptAtUtc { get; init; }

    public DateTime? NextAttemptAtUtc { get; init; }

    public DateTime? DeadLetteredAtUtc { get; init; }
}
