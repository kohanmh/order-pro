using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed class ModuleMessagingOptions
{
    public ModuleOutboxOptions Delivery { get; init; } = new();
    public int ConfirmationTimeoutSeconds { get; init; } = 60;
    public int ConfirmationRetryLimit { get; init; } = 6;
    public bool ProcessConfirmationsOnReceive { get; init; }
    public int MaximumPayloadBytes { get; init; } = 262_144;
    public int OutboxWorkerCount { get; init; } = 1;
    public int InboxWorkerCount { get; init; } = 1;
    public int FreshHeadStartSeconds { get; init; }
    // Opt in per module. Delivery.BatchSize still limits work per worker turn.
    public int ClaimBatchSize { get; init; } = 1;
    public int ConfirmationReceiptBatchSize { get; init; } = 1;
    // Zero disables admission control for first-time confirmation-required publications.
    public int ConfirmationInFlightLimit { get; init; }
    // One ordinary slot follows each configured burst of receipt slots.
    public int ConfirmationOutboxPriorityBurst { get; init; }
    public int ConfirmationInboxPriorityBurst { get; init; }
    public int? EnvelopePrefetchCount { get; init; }
    public int? EnvelopeConcurrentMessageLimit { get; init; }

    internal void Validate()
    {
        Delivery.Validate();
        if (ConfirmationTimeoutSeconds is < 1 or > 86_400 || ConfirmationRetryLimit is < 1 or > 100
            || MaximumPayloadBytes is < 1 or > 1_048_576 || OutboxWorkerCount is < 1 or > 16 || InboxWorkerCount is < 1 or > 16
            || FreshHeadStartSeconds is < 0 or > 60
            || ClaimBatchSize is < 1 or > 32 || ConfirmationReceiptBatchSize is < 1 or > 32
            || ConfirmationInFlightLimit is < 0 or > 50_000
            || ConfirmationOutboxPriorityBurst is < 0 or > 8 || ConfirmationInboxPriorityBurst is < 0 or > 8
            || EnvelopePrefetchCount is < 1 or > 1_024 || EnvelopeConcurrentMessageLimit is < 1 or > 256
            || EnvelopeConcurrentMessageLimit > EnvelopePrefetchCount)
        {
            throw new InvalidOperationException("Invalid unified messaging settings.");
        }
    }
}
