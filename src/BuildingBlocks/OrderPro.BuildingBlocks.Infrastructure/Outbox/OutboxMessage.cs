using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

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

    internal Guid? EventId { get; init; }
    internal EventKind? EventKind { get; init; }
    internal int ContractVersion { get; init; }
    internal string? Headers { get; init; }
    internal string? SourceModule { get; init; }
    internal string? TargetModule { get; init; }
    internal string? Destination { get; init; }
    internal string? RoutingKey { get; init; }
    internal Guid? CorrelationId { get; init; }
    internal Guid? CausationId { get; init; }
    internal ConfirmationMode ConfirmationMode { get; init; }
    internal int ConfirmationTimeout { get; init; }
    internal OutboxStatus? Status { get; init; }
    internal int ConfirmationAttemptCount { get; init; }
    internal DateTime? PublishedAtUtc { get; init; }
    internal DateTime? ConfirmedAtUtc { get; init; }
    internal Guid? LeaseId { get; init; }
    internal DateTime? LeaseUntilUtc { get; init; }
}
