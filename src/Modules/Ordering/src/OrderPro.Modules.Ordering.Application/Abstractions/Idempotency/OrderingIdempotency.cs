using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

internal static class OrderingIdempotency
{
    public static async Task<Result<EvaluatedIdempotency>> EvaluateAsync(
        IRoutingOperationRepository operations,
        string operation,
        string? idempotencyKey,
        object fingerprintSource,
        CancellationToken cancellationToken)
    {
        Result<string> key = RoutingOperationGuard.NormalizeKey(idempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<EvaluatedIdempotency>(key.Error);
        }

        string fingerprint = IdempotencyFingerprint.Compute(fingerprintSource);
        IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
            operations,
            operation,
            key.Value,
            fingerprint,
            cancellationToken);
        if (decision.Error is not null)
        {
            return Result.Failure<EvaluatedIdempotency>(decision.Error);
        }

        return new EvaluatedIdempotency(decision.ShouldReplay, decision.ResourceId, key.Value, fingerprint);
    }

    public static void Claim(
        IRoutingOperationRepository operations,
        EvaluatedIdempotency evaluated,
        string operation,
        Guid resourceId,
        DateTime now) =>
        operations.Insert(RoutingOperation.Create(
            operation,
            evaluated.Key,
            evaluated.Fingerprint,
            resourceId,
            now));
}

internal sealed record EvaluatedIdempotency(
    bool ShouldReplay,
    Guid ResourceId,
    string Key,
    string Fingerprint);
