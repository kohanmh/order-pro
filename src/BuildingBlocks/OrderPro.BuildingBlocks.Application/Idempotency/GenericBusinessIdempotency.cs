using System.Diagnostics;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Composition on top of the existing scoped store. The module's transaction executor still owns the commit.
public sealed class GenericBusinessIdempotency<TModule>(IBusinessIdempotencyStore<TModule> store, IIdempotencyPolicy<TModule> policy)
    : IBusinessIdempotency<TModule>
{
    private static readonly string Module = typeof(TModule).Name;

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
            || operation.CompatibleFingerprints?.Any(candidate => !BusinessIdempotencyFingerprint.IsPreviousDigest(candidate)) == true
            || operation.HistoricalFingerprints?.Any(candidate => !BusinessIdempotencyFingerprint.IsPreviousDigest(candidate)) == true)
        {
            throw new ArgumentException("Idempotency fingerprint is invalid.", nameof(operation));
        }
        return new(policy.CreateIdentity(operation), operation.Fingerprint,
            operation.HistoricalIdentity, operation.HistoricalFingerprints, operation.RecordId,
            CompatibleFingerprints: operation.CompatibleFingerprints);
    }

    public async Task<BusinessIdempotencyResult> InspectAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BusinessIdempotencyResult result = await store.InspectAsync(request, cancellationToken);
        RecordInspection(result);
        return result;
    }

    private static bool IsResourceReplay(BusinessIdempotencyResult result) =>
        result is { Status: BusinessIdempotencyStatus.Replay, ResultVersion: IdempotencyCompletion.LegacyResourceVersion, ResourceId: Guid id } && id != Guid.Empty;

    private static bool IsNonSnapshotReplay(BusinessIdempotencyResult result) => IsResourceReplay(result)
        || result is { Status: BusinessIdempotencyStatus.Replay, ResultVersion: IdempotencyCompletion.NoResponseVersion, ResourceId: null, Payload: null };

    public Result<Guid> ReplayResource(BusinessIdempotencyRequest request, BusinessIdempotencyResult result) =>
        IsResourceReplay(result) && result.ResourceId is Guid id
            ? Result.Success(id) : Result.Failure<Guid>(policy.Conflict(request.Identity.OperationName));

    public Result Replay(BusinessIdempotencyRequest request, BusinessIdempotencyResult result) =>
        IsNonSnapshotReplay(result) ? Result.Success() : Result.Failure(policy.Conflict(request.Identity.OperationName));

    public async Task<Result<Guid>?> InspectResourceReplayAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
    {
        BusinessIdempotencyResult result = await InspectAsync(request, cancellationToken);
        return result.Status == BusinessIdempotencyStatus.Available ? null : ReplayResource(request, result);
    }

    public async Task<Result?> InspectReplayAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken)
    {
        BusinessIdempotencyResult result = await InspectAsync(request, cancellationToken);
        return result.Status == BusinessIdempotencyStatus.Available ? null : Replay(request, result);
    }

    public async Task<Result<Guid>> RecheckResourceAfterFailureAsync(BusinessIdempotencyRequest request, Error originalError, CancellationToken cancellationToken)
    {
        BusinessIdempotencyResult result = await InspectAsync(request, cancellationToken);
        return result.Status is BusinessIdempotencyStatus.Replay or BusinessIdempotencyStatus.Conflict
            ? ReplayResource(request, result) : Result.Failure<Guid>(originalError);
    }

    public async Task<Result> RecheckAfterFailureAsync(BusinessIdempotencyRequest request, Error originalError, CancellationToken cancellationToken)
    {
        BusinessIdempotencyResult result = await InspectAsync(request, cancellationToken);
        return result.Status is BusinessIdempotencyStatus.Replay or BusinessIdempotencyStatus.Conflict
            ? Replay(request, result) : Result.Failure(originalError);
    }

    public async Task<TResult?> InspectWithReplayAsync<TResult>(BusinessIdempotencyRequest request,
        Func<BusinessIdempotencyResult, CancellationToken, Task<TResult?>> read, Func<Error, TResult> failure,
        CancellationToken cancellationToken) where TResult : Result
    {
        BusinessIdempotencyResult result = await InspectAsync(request, cancellationToken);
        return result.Status == BusinessIdempotencyStatus.Available || IsNonSnapshotReplay(result)
            ? await read(result, cancellationToken) : failure(policy.Conflict(request.Identity.OperationName));
    }

    public async Task<bool> IsClaimedAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
        (await InspectAsync(request, cancellationToken)).Status != BusinessIdempotencyStatus.Available;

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

    public Task<Result> ExecuteWithReplayAsync(BusinessIdempotencyRequest request,
        Func<IIdempotencyReservationScope, CancellationToken, Task<IdempotencyMutation>> stage,
        Func<BusinessIdempotencyResult, CancellationToken, Task<Result>> replay, Func<Error, Result> failure,
        CancellationToken cancellationToken) => ExecuteCoreAsync(request, async (scope, ct) =>
        {
            IdempotencyMutation mutation = await stage(scope, ct);
            return new Staged<Result>(mutation.Result, () => mutation.Completion
                ?? throw new InvalidOperationException("Successful idempotent mutations must provide completion evidence."));
        }, (result, ct) => IsNonSnapshotReplay(result) ? replay(result, ct)
            : Task.FromResult(failure(policy.Conflict(request.Identity.OperationName))), failure, cancellationToken);

    public Task<Result<TResponse>> ExecuteAsync<TResponse>(BusinessIdempotencyRequest request, IdempotencyResponse<TResponse> response,
        Func<CancellationToken, Task<IdempotencyMutation<TResponse>>> stage, CancellationToken cancellationToken) =>
        ExecuteAsync(request, response, (_, ct) => stage(ct), cancellationToken);

    public Task<Result<TResponse>> ExecuteAsync<TResponse>(BusinessIdempotencyRequest request, IdempotencyResponse<TResponse> response,
        Func<IIdempotencyReservationScope, CancellationToken, Task<IdempotencyMutation<TResponse>>> stage, CancellationToken cancellationToken) =>
        ExecuteCoreAsync(request, async (scope, ct) =>
        {
            IdempotencyMutation<TResponse> mutation = await stage(scope, ct);
            return new Staged<Result<TResponse>>(mutation.Result, () => Serialize(response, mutation));
        }, (result, _) => Task.FromResult(ReplaySnapshot(request, response, result)), Result.Failure<TResponse>, cancellationToken);

    private static IdempotencyCompletion Serialize<TResponse>(IdempotencyResponse<TResponse> response, IdempotencyMutation<TResponse> mutation)
    {
        if (mutation.CompletedUtc is not DateTime completedUtc)
        {
            throw new InvalidOperationException("Successful typed mutations must provide completion evidence.");
        }
        return IdempotencyResponseSerializer.Serialize(response, mutation.Result.Value, completedUtc, mutation.ResourceId, Record);
    }

    private Result<TResponse> ReplaySnapshot<TResponse>(BusinessIdempotencyRequest request, IdempotencyResponse<TResponse> response, BusinessIdempotencyResult result)
    {
        string? failure = IdempotencyResponseSerializer.Deserialize(response, result, out TResponse? value);
        if (failure is null && value is not null)
        {
            if (result.ResultVersion != response.Version)
            {
                Record("legacy_response_replay");
            }
            return Result.Success(value);
        }
        Record(failure ?? "snapshot_invalid_structure");
        return Result.Failure<TResponse>(policy.Conflict(request.Identity.OperationName));
    }

    private async Task<TResult> ExecuteCoreAsync<TResult>(BusinessIdempotencyRequest request,
        Func<IIdempotencyReservationScope, CancellationToken, Task<Staged<TResult>>> stage,
        Func<BusinessIdempotencyResult, CancellationToken, Task<TResult>> replay, Func<Error, TResult> failure,
        CancellationToken cancellationToken) where TResult : Result
    {
        long started = Stopwatch.GetTimestamp();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Record("reserve_attempt");
            BusinessIdempotencyResult primary = await store.ReserveAsync(request, cancellationToken);
            if (primary.Status != BusinessIdempotencyStatus.Reserved)
            {
                if (primary.Status != BusinessIdempotencyStatus.Replay)
                {
                    Record(primary.Status == BusinessIdempotencyStatus.Incomplete ? "incomplete" : "conflict");
                    return failure(policy.Conflict(request.Identity.OperationName));
                }
                TResult replayed = await replay(primary, cancellationToken);
                Record(replayed.IsSuccess ? "replay" : "replay_rejected");
                if (primary.IsLegacyReplay && replayed.IsSuccess)
                {
                    Record("legacy_replay");
                }
                return replayed;
            }

            Record("reserved");
            var scope = new ReservationScope(store, policy, primary);
            try
            {
                Staged<TResult> mutation = await stage(scope, cancellationToken);
                await scope.SealAsync();
                if (mutation.Result.IsFailure)
                {
                    return mutation.Result;
                }
                if (scope.Error is { } error)
                {
                    return failure(error);
                }
                cancellationToken.ThrowIfCancellationRequested();
                IdempotencyCompletion primaryCompletion = mutation.Complete();
                cancellationToken.ThrowIfCancellationRequested();
                foreach (OwnedReservation owned in scope.Owned)
                {
                    store.CompleteVersioned(owned.Reservation, owned.Completion?.CompleteAt(primaryCompletion.CompletedUtc) ?? primaryCompletion);
                }
                Record("completion_staged"); // The owning transaction may still roll back; not a commit metric.
                return mutation.Result;
            }
            finally
            {
                // Observe a pending reservation before allowing the transaction owner to roll back or dispose the context.
                await scope.AbortAsync();
            }
        }
        finally
        {
            BusinessIdempotencyDiagnostics.RecordDuration(Module, started);
        }
    }

    private static void Record(string outcome) => BusinessIdempotencyDiagnostics.Record(Module, outcome);

    private static void RecordInspection(BusinessIdempotencyResult result)
    {
        switch (result.Status)
        {
            case BusinessIdempotencyStatus.Replay:
                Record(result.IsLegacyReplay ? "inspect_legacy_replay" : "inspect_replay");
                break;
            case BusinessIdempotencyStatus.Conflict:
                Record("inspect_conflict");
                break;
            case BusinessIdempotencyStatus.Incomplete:
                Record("inspect_incomplete");
                break;
        }
    }

    private sealed record Staged<TResult>(TResult Result, Func<IdempotencyCompletion> Complete) where TResult : Result;
    private sealed record OwnedReservation(BusinessIdempotencyResult Reservation, IdempotencySecondaryCompletion? Completion = null);

    private sealed class ReservationScope(IBusinessIdempotencyStore<TModule> store, IIdempotencyPolicy<TModule> policy,
        BusinessIdempotencyResult primary) : IIdempotencyReservationScope
    {
        private readonly object gate = new();
        private bool active = true;
        private Task<Result>? pending;
        public List<OwnedReservation> Owned { get; } = [new(primary)];
        public Error? Error { get; private set; }

        public Task<Result> ReserveAdditionalAsync(BusinessIdempotencyRequest request, CancellationToken cancellationToken) =>
            ReserveAsync(request, null, cancellationToken);

        public Task<Result> ReserveAdditionalAsync(BusinessIdempotencyRequest request, IdempotencySecondaryCompletion completion, CancellationToken cancellationToken) =>
            ReserveAsync(request, completion, cancellationToken);

        private Task<Result> ReserveAsync(BusinessIdempotencyRequest request, IdempotencySecondaryCompletion? completion, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (!active || pending?.IsCompletedSuccessfully == false)
                {
                    throw new InvalidOperationException("Additional reservations must be awaited sequentially inside their owning mutation.");
                }
                pending = ReserveCoreAsync(request, completion, cancellationToken);
                return pending;
            }
        }

        private async Task<Result> ReserveCoreAsync(BusinessIdempotencyRequest request, IdempotencySecondaryCompletion? completion, CancellationToken cancellationToken)
        {
            if (Error is { } previous)
            {
                return Result.Failure(previous);
            }
            Record("additional_reserve_attempt");
            BusinessIdempotencyResult reservation = await store.ReserveAsync(request, cancellationToken);
            if (reservation.Status != BusinessIdempotencyStatus.Reserved)
            {
                Error = policy.Conflict(request.Identity.OperationName);
                Record("additional_reservation_failure");
                return Result.Failure(Error);
            }
            Owned.Add(new(reservation, completion));
            Record("additional_reserved");
            return Result.Success();
        }

        public async Task SealAsync()
        {
            Task<Result>? outstanding = Close();
            if (outstanding is not null)
            {
                bool notAwaited = !outstanding.IsCompleted;
                await outstanding;
                if (notAwaited)
                {
                    throw new InvalidOperationException("Await additional reservations before returning the staged mutation.");
                }
            }
        }

        public async Task AbortAsync()
        {
            Task<Result>? outstanding = Close();
            if (outstanding is not null)
            {
                await ((Task)outstanding).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        private Task<Result>? Close()
        {
            lock (gate)
            {
                active = false;
                return pending;
            }
        }
    }
}
