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
