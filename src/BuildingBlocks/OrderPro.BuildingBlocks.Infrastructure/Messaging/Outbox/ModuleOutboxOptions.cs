using System.Security.Cryptography;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

public sealed class ModuleOutboxOptions
{
    public bool Enabled { get; init; }
    public int BatchSize { get; init; } = 32;
    public int MaxAttempts { get; init; } = 12;
    public int PollMilliseconds { get; init; } = 1_000;
    public int PublishTimeoutSeconds { get; init; } = 10;
    public int LeaseSeconds { get; init; } = 45;
    public int InitialRetryMilliseconds { get; init; } = 2_000;
    public int MaxRetryMilliseconds { get; init; } = 60_000;
    public int DeliveredRetentionHours { get; init; } = 168;

    internal void Validate()
    {
        if (BatchSize is < 1 or > 200 || MaxAttempts is < 1 or > 100 || PollMilliseconds is < 50 or > 60_000
            || PublishTimeoutSeconds is < 1 or > 120 || LeaseSeconds <= PublishTimeoutSeconds + 1 || LeaseSeconds > 600
            || InitialRetryMilliseconds is < 1 or > 600_000 || MaxRetryMilliseconds < InitialRetryMilliseconds
            || MaxRetryMilliseconds > 3_600_000 || DeliveredRetentionHours is < 1 or > 8_760)
        {
            throw new InvalidOperationException("Invalid module outbox settings.");
        }
    }

    internal int RetryDelay(int attempt)
    {
        double baseDelay = Math.Min(MaxRetryMilliseconds, InitialRetryMilliseconds * Math.Pow(2, attempt - 1));
        return (int)Math.Min(MaxRetryMilliseconds, baseDelay + RandomNumberGenerator.GetInt32(21) * baseDelay / 100);
    }
}
