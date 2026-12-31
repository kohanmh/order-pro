using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartIdempotency
{
    internal static async Task<Result<EvaluatedIdempotency>> EvaluateSharedAsync(
        IBusinessIdempotency<OrderingWriteModule> executor, Guid userId, string operation,
        string? key, object fingerprintSource, CancellationToken cancellationToken)
    {
        Result<string> scoped = RoutingOperationGuard.ScopedKey(userId, key);
        return scoped.IsFailure
            ? Result.Failure<EvaluatedIdempotency>(scoped.Error)
            : await OrderingIdempotency.EvaluateAsync(executor, operation, scoped.Value, fingerprintSource, cancellationToken);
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
