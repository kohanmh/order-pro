using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public interface IBusinessIdempotency<TModule>
{
    Result ValidateKey(string? key);
    Task<IdempotencyInspection<TResult>> InspectAsync<TResult>(IdempotencyExecution<TModule, TResult> operation, CancellationToken cancellationToken) where TResult : Result;

    // Advisory only. Special definitions retain their scalar behavior; reserve in the owning transaction.
    Task<IReadOnlyList<IdempotencyInspection<TResult>>> InspectBatchAsync<TResult>(
        IReadOnlyList<IdempotencyExecution<TModule, TResult>> operations, CancellationToken cancellationToken) where TResult : Result;

    // Preflight and preparation are outside the write transaction. The supplied transaction owner invokes
    // the bound reservation callback within its existing transaction and returns only after commit/rollback.
    Task<TResult> ExecuteAsync<TResult, TPrepared>(IdempotencyExecution<TModule, TResult> operation,
        IdempotencyPreflightPlan<TModule, TResult> preflight,
        Func<IdempotencyPreparationContext, CancellationToken, Task<IdempotencyPreparation<TPrepared>>> prepare,
        Func<TPrepared, IdempotencyReservedMutation<TModule, TResult>, CancellationToken, Task<TResult>> executeInTransaction,
        CancellationToken cancellationToken) where TResult : Result;

    // Partial-success batches use one instance per transaction attempt. A failed item must
    // leave no business changes; the shared executor releases only its own new reservation.
    Task<IdempotencyBatchResult<TResult>> ExecuteAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        IdempotencyBatch<TModule> batch, Func<CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken) where TResult : Result;

    // Execute and observe each item in input order inside the caller's existing transaction.
    Task ExecuteBatchAsync<TResult>(
        IReadOnlyList<IdempotencyExecution<TModule, TResult>> operations,
        Func<int, CancellationToken, Task<TResult>> stage,
        Action<int, IdempotencyBatchResult<TResult>> observe,
        CancellationToken cancellationToken) where TResult : Result;

    // The caller MUST own the existing write transaction. No SaveChanges, commit, rollback or retries here.
    Task<TResult> ExecuteAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        Func<CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken) where TResult : Result;
    Task<TResult> ExecuteAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        Func<IIdempotencyReservationScope<TModule>, CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken) where TResult : Result;
    // Explicit legacy path: a successful mutation may deliberately produce no resource receipt.
    // Guid.Empty means release this new reservation, leaving the owning transaction responsible for the business result.
    Task<Result<Guid>> ExecuteResourceOrReleaseAsync(IdempotencyExecution<TModule, Result<Guid>> operation,
        Func<CancellationToken, Task<Result<Guid>>> stage, CancellationToken cancellationToken) =>
        throw new NotSupportedException("The executor does not support an optional resource receipt.");
}