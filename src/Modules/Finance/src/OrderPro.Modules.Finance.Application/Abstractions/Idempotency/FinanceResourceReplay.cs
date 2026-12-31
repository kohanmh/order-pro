using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

internal static class FinanceResourceReplay
{
    // Finance's existing contract maps the current resource on replay. Keep the load in the
    // caller's transaction and return its original business error without storing a DTO snapshot.
    internal static async Task<Result<T>> ResolveAsync<T>(
        IBusinessIdempotency<FinanceWriteModule> executor,
        IdempotencyExecution<FinanceWriteModule, Result<Guid>> operation,
        Func<IIdempotencyReservationScope<FinanceWriteModule>, CancellationToken, Task<Result<T>>> stage,
        Func<T, Guid> resourceId,
        Func<Guid, CancellationToken, Task<Result<T>>> replay,
        CancellationToken cancellationToken)
    {
        Result<T>? staged = null;
        Result<Guid> receipt = await executor.ExecuteAsync(operation, async (scope, token) =>
        {
            staged = await stage(scope, token);
            return staged.IsFailure ? Result.Failure<Guid>(staged.Error) : Result.Success(resourceId(staged.Value));
        }, cancellationToken);
        return receipt.IsFailure ? Result.Failure<T>(receipt.Error) : staged ?? await replay(receipt.Value, cancellationToken);
    }
}
