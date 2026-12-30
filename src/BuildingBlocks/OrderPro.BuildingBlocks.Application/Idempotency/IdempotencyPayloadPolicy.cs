namespace OrderPro.BuildingBlocks.Application.Idempotency;

internal static class IdempotencyPayloadPolicy
{
    internal static int ResolveLimit(int? configured)
    {
        if (configured is <= 0 or > IdempotencyCompletion.MaxPayloadLength)
        {
            throw new ArgumentOutOfRangeException(nameof(configured), "Idempotency payload limit must be within the database capacity.");
        }
        return configured ?? IdempotencyCompletion.MaxPayloadLength;
    }

    // nvarchar(n) stores n UTF-16 code units. String.Length includes surrogate pairs and trailing spaces,
    // and measures the final JSON (including all escape sequences), not the source DTO or SQL LEN.
    internal static void EnsureFits(string payload, int limit, string strategy, Action<string> record)
    {
        if (payload.Length > limit)
        {
            record("oversized_payload");
            throw new InvalidOperationException($"Idempotency {strategy} payload exceeds its limit: {payload.Length} UTF-16 code units, limit {limit}.");
        }
    }
}
