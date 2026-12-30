using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

#pragma warning disable S2326 // Marker selects the owning scoped executor.
public interface IBusinessIdempotency<TModule>
{
    bool IsValidKey(string? key);
    Error KeyRequired { get; }
    BusinessIdempotencyRequest Prepare(IdempotencyOperation operation);
    Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);
    Result<Guid> ReplayResource(BusinessIdempotencyRequest request, BusinessIdempotencyResult result);
    Result Replay(BusinessIdempotencyRequest request, BusinessIdempotencyResult result);

    Task<Result<Guid>?> InspectResourceReplayAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);
    Task<Result?> InspectReplayAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);
    Task<Result<Guid>> RecheckResourceAfterFailureAsync(BusinessIdempotencyRequest request, Error originalError, CancellationToken cancellationToken);
    Task<Result> RecheckAfterFailureAsync(BusinessIdempotencyRequest request, Error originalError, CancellationToken cancellationToken);
    Task<TResult?> InspectWithReplayAsync<TResult>(BusinessIdempotencyRequest request,
        Func<BusinessIdempotencyResult, CancellationToken, Task<TResult?>> read, Func<Error, TResult> failure,
        CancellationToken cancellationToken) where TResult : Result;
    Task<bool> IsClaimedAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken);

    Task<Result<TResponse>> ExecuteAsync<TResponse>(BusinessIdempotencyRequest request, IdempotencyResponse<TResponse> response,
        Func<CancellationToken, Task<IdempotencyMutation<TResponse>>> stage, CancellationToken cancellationToken);
    Task<Result<TResponse>> ExecuteAsync<TResponse>(BusinessIdempotencyRequest request, IdempotencyResponse<TResponse> response,
        Func<IIdempotencyReservationScope, CancellationToken, Task<IdempotencyMutation<TResponse>>> stage, CancellationToken cancellationToken);

    // The caller MUST own the existing write transaction. No SaveChanges, commit, rollback or retries here.
    Task<Result> ExecuteForResourceAsync(BusinessIdempotencyRequest request, Func<CancellationToken, Task<IdempotencyMutation>> stage,
        CancellationToken cancellationToken, Action? onReplay = null);
    Task<Result> ExecuteAsync(BusinessIdempotencyRequest request, Func<CancellationToken, Task<IdempotencyMutation>> stage,
        CancellationToken cancellationToken);
    Task<Result> ExecuteWithReplayAsync(BusinessIdempotencyRequest request,
        Func<IIdempotencyReservationScope, CancellationToken, Task<IdempotencyMutation>> stage,
        Func<BusinessIdempotencyResult, CancellationToken, Task<Result>> replay, Func<Error, Result> failure,
        CancellationToken cancellationToken);
}
#pragma warning restore S2326
