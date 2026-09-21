using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Routing;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal static class IdempotencyFingerprint
{
    public static string Compute(object value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
}

internal static class RoutingOperationGuard
{
    public static Result<string> NormalizeKey(string? key)
    {
        string value = (key ?? string.Empty).Trim();
        return value.Length is 0 or > 160
            ? Result.Failure<string>(OrderingErrors.IdempotencyKeyRequired)
            : value;
    }

    public static Result<string> ScopedKey(Guid userId, string? key)
    {
        Result<string> normalized = NormalizeKey(key);
        if (normalized.IsFailure)
        {
            return normalized;
        }

        string scoped = userId.ToString("N") + ":" + normalized.Value;
        return scoped.Length > 160
            ? Result.Failure<string>(OrderingErrors.IdempotencyKeyTooLong)
            : scoped;
    }

    public static async Task<IdempotencyDecision> EvaluateAsync(
        IRoutingOperationRepository operations,
        string operation,
        string key,
        string fingerprint,
        CancellationToken cancellationToken)
    {
        RoutingOperation? existing = await operations.GetAsync(operation, key, cancellationToken);
        if (existing is null)
        {
            return IdempotencyDecision.Proceed();
        }

        return existing.RequestFingerprint == fingerprint
            ? IdempotencyDecision.Replay(existing.ResourceId)
            : IdempotencyDecision.Fail(OrderingErrors.IdempotencyConflict);
    }
}

internal static class RowVersionParser
{
    public static Result<byte[]> Parse(string? rowVersion)
    {
        try
        {
            return Convert.FromBase64String(rowVersion ?? string.Empty);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(OrderingErrors.InvalidRowVersion);
        }
    }

    public static Result EnsureMatch(byte[] current, string? supplied)
    {
        if (string.IsNullOrWhiteSpace(supplied))
        {
            return Result.Failure(OrderingErrors.ConcurrencyConflict);
        }

        Result<byte[]> parsed = Parse(supplied);
        if (parsed.IsFailure)
        {
            return Result.Failure(parsed.Error);
        }

        return current.AsSpan().SequenceEqual(parsed.Value)
            ? Result.Success()
            : Result.Failure(OrderingErrors.ConcurrencyConflict);
    }

    public static string ToBase64(byte[] rowVersion) => Convert.ToBase64String(rowVersion);
}

internal static class OrderingLimit
{
    public static int Clamp(int? limit, int fallback = 100, int max = 250)
    {
        int value = limit ?? fallback;
        return Math.Clamp(value, 1, max);
    }
}
