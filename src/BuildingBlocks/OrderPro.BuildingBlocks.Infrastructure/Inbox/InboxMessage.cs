using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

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

    internal Guid? MessageId { get; init; }
    internal Guid? EventId { get; init; }
    internal string? HandlerKey { get; init; }
    internal int ContractVersion { get; init; }
    internal string? PayloadHash { get; init; }
    internal string? SourceModule { get; init; }
    internal Guid? CorrelationId { get; init; }
    internal Guid? CausationId { get; init; }
    internal InboxStatus? Status { get; init; }
    internal Guid? LeaseId { get; init; }
    internal DateTime? LeaseUntilUtc { get; init; }
}
