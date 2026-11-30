

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

internal sealed class OutboxOptions
{
    public int IntervalInSeconds { get; init; }

    public int BatchSize { get; init; }

    public int MaxAttempts { get; init; } = 10;
}
