namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Physical storage contract only. This does not expose fingerprint generation,
// operation definitions or receipt lifecycle to persistence configurations.
public static class IdempotencyFingerprintCapacity
{
    public const int MaxLength = 64;

    // Legacy raw callers require only a nonblank value within the physical limit.
    public static void Validate(string fingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        if (fingerprint.Length > MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(fingerprint));
        }
    }
}
