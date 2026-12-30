using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// The advanced context is owned by one mutation. It never exposes a raw reservation or the store.
public interface IIdempotencyReservationScope<TModule>
{
    Task<Result> ReserveAdditionalAsync(IdempotencyExecution<TModule, Result> operation, CancellationToken cancellationToken);
    Task<Result> ReserveAdditionalAsync(IdempotencyOperation<TModule> operation, CancellationToken cancellationToken);
    Task<Result> ReserveAdditionalAsync(IdempotencyOperation<TModule> operation, IdempotencySecondaryCompletion completion, CancellationToken cancellationToken);
    void SetResourceReference(Guid resourceId);
    void SetCompletionTime(DateTime businessTimestamp);
}
