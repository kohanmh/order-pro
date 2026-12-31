using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static class InventoryResourceReplay
{
    // Inventory's existing contract maps the current resource on replay. Keep the load in the
    // caller's transaction and return its original business error without storing a DTO snapshot.
    internal static async Task<Result<T>> ResolveAsync<T>(
        IBusinessIdempotency<InventoryWriteModule> executor,
        IdempotencyExecution<InventoryWriteModule, Result<Guid>> operation,
        Func<IIdempotencyReservationScope<InventoryWriteModule>, CancellationToken, Task<Result<T>>> stage,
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
