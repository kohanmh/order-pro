using OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed class ModuleMessagingOptions
{
    public ModuleOutboxOptions Delivery { get; init; } = new();
    public int ConfirmationTimeoutSeconds { get; init; } = 60;
    public int ConfirmationRetryLimit { get; init; } = 6;
    public int MaximumPayloadBytes { get; init; } = 262_144;
    public int OutboxWorkerCount { get; init; } = 1;
    public int InboxWorkerCount { get; init; } = 1;
    public int FreshHeadStartSeconds { get; init; }
    public int? EnvelopePrefetchCount { get; init; }
    public int? EnvelopeConcurrentMessageLimit { get; init; }

    internal void Validate()
    {
        Delivery.Validate();
        if (ConfirmationTimeoutSeconds is < 1 or > 86_400 || ConfirmationRetryLimit is < 1 or > 100
            || MaximumPayloadBytes is < 1 or > 1_048_576 || OutboxWorkerCount is < 1 or > 16 || InboxWorkerCount is < 1 or > 16
            || FreshHeadStartSeconds is < 0 or > 60
            || EnvelopePrefetchCount is < 1 or > 1_024 || EnvelopeConcurrentMessageLimit is < 1 or > 256
            || EnvelopeConcurrentMessageLimit > EnvelopePrefetchCount)
        {
            throw new InvalidOperationException("Invalid unified messaging settings.");
        }
    }
}
