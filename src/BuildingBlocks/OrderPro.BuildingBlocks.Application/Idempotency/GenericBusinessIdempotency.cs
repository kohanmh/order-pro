using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Composition on top of the existing scoped store. The module's transaction executor still owns the commit.
public sealed class GenericBusinessIdempotency<TModule>(IBusinessIdempotencyStore<TModule> store, IIdempotencyPolicy<TModule> policy)
    : IBusinessIdempotency<TModule>
{
    public bool IsValidKey(string? key) => key?.Trim().Length is > 0 and <= IdempotencyIdentity.MaxKeyLength;
    public Error KeyRequired => policy.KeyRequired;

    public BusinessIdempotencyRequest Prepare(IdempotencyOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (!IsValidKey(operation.Key))
        {
            throw new ArgumentException("Idempotency key is invalid.", nameof(operation));
        }
        if (!BusinessIdempotencyFingerprint.IsVersion2(operation.Fingerprint)
            || operation.CompatibleFingerprints?.Any(candidate => !BusinessIdempotencyFingerprint.IsPreviousDigest(candidate)) == true)
        {
            throw new ArgumentException("Idempotency fingerprint is invalid.", nameof(operation));
        }
        return new(policy.CreateIdentity(operation.Name, operation.Key), operation.Fingerprint,
            operation.HistoricalIdentity, operation.HistoricalFingerprints, operation.RecordId,
            CompatibleFingerprints: operation.CompatibleFingerprints);
    }

    public Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
        store.InspectAsync(request, cancellationToken);

    public Result<Guid> ReplayResource(BusinessIdempotencyRequest request, BusinessIdempotencyResult result) =>
        result is { Status: BusinessIdempotencyStatus.Replay, ResourceId: Guid id }
            ? Result.Success(id) : Result.Failure<Guid>(policy.Conflict(request.Identity.OperationName));

    public Result Replay(BusinessIdempotencyRequest request, BusinessIdempotencyResult result) =>
        result.Status == BusinessIdempotencyStatus.Replay ? Result.Success() : Result.Failure(policy.Conflict(request.Identity.OperationName));

    public Task<Result> ExecuteForResourceAsync(BusinessIdempotencyRequest request, Func<CancellationToken, Task<IdempotencyMutation>> stage,
        CancellationToken cancellationToken, Action? onReplay = null) => ExecuteWithReplayAsync(request, (_, ct) => stage(ct),
        (result, _) =>
        {
            onReplay?.Invoke();
            return Task.FromResult<Result>(ReplayResource(request, result));
        }, error => Result.Failure<Guid>(error), cancellationToken);

    public Task<Result> ExecuteAsync(BusinessIdempotencyRequest request, Func<CancellationToken, Task<IdempotencyMutation>> stage,
        CancellationToken cancellationToken) => ExecuteWithReplayAsync(request, (_, ct) => stage(ct),
        (result, _) => Task.FromResult(Replay(request, result)), Result.Failure, cancellationToken);

    public async Task<Result> ExecuteWithReplayAsync(BusinessIdempotencyRequest request,
        Func<IIdempotencyReservationScope, CancellationToken, Task<IdempotencyMutation>> stage,
        Func<BusinessIdempotencyResult, CancellationToken, Task<Result>> replay, Func<Error, Result> failure,
        CancellationToken cancellationToken)
    {
        BusinessIdempotencyResult primary = await store.ReserveAsync(request, cancellationToken);
        if (primary.Status != BusinessIdempotencyStatus.Reserved)
        {
            return primary.Status == BusinessIdempotencyStatus.Replay
                ? await replay(primary, cancellationToken) : failure(policy.Conflict(request.Identity.OperationName));
        }

        var scope = new ReservationScope(store, policy, primary);
        try
        {
            IdempotencyMutation mutation = await stage(scope, cancellationToken);
            if (mutation.Result.IsFailure)
            {
                return mutation.Result;
            }
            if (scope.Error is { } error)
            {
                return failure(error);
            }
            if (mutation.ResourceId == Guid.Empty)
            {
                throw new InvalidOperationException("Successful idempotent mutations must provide completion evidence.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            foreach (BusinessIdempotencyResult reservation in scope.Owned)
            {
                store.Complete(reservation, mutation.ResourceId, mutation.CompletedUtc, mutation.Payload);
            }
            return mutation.Result;
        }
        finally
        {
            scope.Close();
        }
    }

    private sealed class ReservationScope(IBusinessIdempotencyStore<TModule> store, IIdempotencyPolicy<TModule> policy,
        BusinessIdempotencyResult primary) : IIdempotencyReservationScope
    {
        private bool active = true;
        public List<BusinessIdempotencyResult> Owned { get; } = [primary];
        public Error? Error { get; private set; }

        public async Task<Result> ReserveAdditionalAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
        {
            if (!active)
            {
                throw new InvalidOperationException("An idempotency reservation scope cannot escape its staged mutation.");
            }
            if (Error is { } previous)
            {
                return Result.Failure(previous);
            }
            BusinessIdempotencyResult reservation = await store.ReserveAsync(request, cancellationToken);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                Error = policy.Conflict(request.Identity.OperationName);
                return Result.Failure(Error);
            }
            Owned.Add(reservation);
            return Result.Success();
        }

        public void Close() => active = false;
    }
}
