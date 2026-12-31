using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal static class IdempotencyFingerprint
{
    public static string Compute(object value) =>
        BusinessIdempotencyFingerprint.ComputeLegacyJsonValue(value, upperCase: true);
}

internal static class RoutingOperationGuard
{
    public static Result<string> NormalizeKey(string? key)
    {
        return IdempotencyKey.TryCreate(key, out IdempotencyKey? value) ? value.Value : Result.Failure<string>(OrderingErrors.IdempotencyKeyRequired);
    }

    public static Result<string> ScopedKey(Guid userId, string? key)
    {
        Result<string> normalized = NormalizeKey(key);
        if (normalized.IsFailure)
        {
            return normalized;
        }

        string scoped = userId.ToString("N") + ":" + normalized.Value;
        return scoped.Length > IdempotencyKey.MaxLength
            ? Result.Failure<string>(OrderingErrors.IdempotencyKeyTooLong)
            : scoped;
    }

    public static async Task<IdempotencyDecision> EvaluateAsync(
        IBusinessIdempotency<OrderingWriteModule> executor, string operation, string key, string fingerprint,
        CancellationToken cancellationToken)
    {
        IdempotencyExecution<OrderingWriteModule, Result<Guid>> definition = IdempotencyExecution<OrderingWriteModule>.Resource(
            new IdempotencyOperation<OrderingWriteModule>(operation, key, BusinessIdempotencyFingerprint.UpgradeLegacyDigest(fingerprint)));
        IdempotencyInspection<Result<Guid>> inspected = await executor.InspectAsync(definition, cancellationToken);
        if (!inspected.HasResult)
        {
            return IdempotencyDecision.Proceed() with { Definition = definition };
        }
        return inspected.Result.IsFailure ? IdempotencyDecision.Fail(inspected.Result.Error)
            : IdempotencyDecision.Replay(inspected.Result.Value) with { Definition = definition };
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
