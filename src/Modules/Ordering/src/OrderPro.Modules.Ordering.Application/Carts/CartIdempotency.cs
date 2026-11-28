using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartIdempotency
{
    public static async Task<Result<IdempotencyDecision>> EvaluateScopedAsync(
        IRoutingOperationRepository operations,
        Guid userId,
        string operation,
        string? key,
        object fingerprintSource,
        CancellationToken cancellationToken)
    {
        Result<string> scoped = RoutingOperationGuard.ScopedKey(userId, key);
        if (scoped.IsFailure)
        {
            return Result.Failure<IdempotencyDecision>(scoped.Error);
        }

        string fingerprint = IdempotencyFingerprint.Compute(fingerprintSource);
        return await RoutingOperationGuard.EvaluateAsync(
            operations,
            operation,
            scoped.Value,
            fingerprint,
            cancellationToken);
    }

    public static Result Claim(
        IRoutingOperationRepository operations,
        Guid userId,
        string operation,
        string? key,
        object fingerprintSource,
        Guid resourceId,
        DateTime now)
    {
        Result<string> scoped = RoutingOperationGuard.ScopedKey(userId, key);
        if (scoped.IsFailure)
        {
            return Result.Failure(scoped.Error);
        }

        operations.Insert(RoutingOperation.Create(
            operation,
            scoped.Value,
            IdempotencyFingerprint.Compute(fingerprintSource),
            resourceId,
            now));

        return Result.Success();
    }

    public static Result<Guid?> ReplayOrProceed(IdempotencyDecision decision)
    {
        if (decision.Error is not null)
        {
            return Result.Failure<Guid?>(decision.Error);
        }

        return decision.ShouldReplay
            ? Result.Success<Guid?>(decision.ResourceId)
            : Result.Success<Guid?>(null);
    }
}
