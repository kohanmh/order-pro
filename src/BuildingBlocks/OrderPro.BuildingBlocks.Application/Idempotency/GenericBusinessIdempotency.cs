using System.Diagnostics;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Composition over the existing scoped store; the owning transaction still owns the commit.
public sealed class GenericBusinessIdempotency<TModule>(IBusinessIdempotencyStore<TModule> store, IIdempotencyPolicy<TModule> policy, IDateTimeProvider clock)
    : IBusinessIdempotency<TModule>
{
    private static readonly string Module = typeof(TModule).Name;

    public Result ValidateKey(string? key) => IdempotencyKey.TryCreate(key, out _)
        ? Result.Success() : Result.Failure(policy.KeyRequired);

    private BusinessIdempotencyRequest Prepare(IdempotencyOperation<TModule> operation, IdempotencyKey canonical)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (!BusinessIdempotencyFingerprint.IsVersion2(operation.Fingerprint)
            || operation.CompatibleFingerprints?.Any(candidate => !BusinessIdempotencyFingerprint.IsPreviousDigest(candidate)) == true
            || operation.HistoricalFingerprints?.Any(candidate => !BusinessIdempotencyFingerprint.IsPreviousDigest(candidate)) == true)
        {
            throw new ArgumentException("Idempotency fingerprint is invalid.", nameof(operation));
        }
        return new(policy.CreateIdentity(operation.Key == canonical.Value ? operation : operation with { Key = canonical.Value }), operation.Fingerprint,
            operation.HistoricalIdentity, operation.HistoricalFingerprints, operation.RecordId,
            CompatibleFingerprints: operation.CompatibleFingerprints);
    }

    public async Task<IdempotencyInspection<TResult>> InspectAsync<TResult>(IdempotencyExecution<TModule, TResult> operation, CancellationToken cancellationToken) where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical))
        {
            return new(IdempotencyInspectionStatus.Conflict, operation.Failure(policy.KeyRequired), operation.Failure, true);
        }
        return await InspectCoreAsync(operation, Prepare(operation.Operation, canonical), cancellationToken);
    }

    public async Task<IReadOnlyList<IdempotencyInspection<TResult>>> InspectBatchAsync<TResult>(
        IReadOnlyList<IdempotencyExecution<TModule, TResult>> operations, CancellationToken cancellationToken) where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(operations);
        cancellationToken.ThrowIfCancellationRequested();
        Record("inspect_batch_attempt");
        var results = new IdempotencyInspection<TResult>[operations.Count];
        var pending = new List<(int Index, IdempotencyExecution<TModule, TResult> Operation, BusinessIdempotencyRequest Request)>(
            Math.Min(operations.Count, IdempotencyInspectionBatch.MaxSize));

        async Task FlushAsync()
        {
            if (pending.Count == 0)
            {
                return;
            }
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<BusinessIdempotencyResult> receipts = await store.InspectBatchAsync(
                pending.Select(item => item.Request).ToArray(), cancellationToken);
            if (receipts.Count != pending.Count)
            {
                throw new InvalidOperationException("Inspection batch returned an invalid result count.");
            }
            for (int j = 0; j < pending.Count; j++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                (int Index, IdempotencyExecution<TModule, TResult> Operation, BusinessIdempotencyRequest Request) item = pending[j];
                Record("inspect_attempt");
                results[item.Index] = await ResolveInspectionAsync(item.Operation, item.Request, receipts[j], cancellationToken);
            }
            pending.Clear();
        }

        for (int i = 0; i < operations.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IdempotencyExecution<TModule, TResult> operation = operations[i];
            ArgumentNullException.ThrowIfNull(operation);
            if (!IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical))
            {
                results[i] = new(IdempotencyInspectionStatus.Conflict, operation.Failure(policy.KeyRequired), operation.Failure, true);
                continue;
            }
            BusinessIdempotencyRequest request = Prepare(operation.Operation, canonical);
            if (request.HistoricalIdentity is not null || request.RecordId is not null || operation.Available is not null
                || operation.OnReplay is not null || operation.RequiresScalarInspection)
            {
                // Legacy identities and business reference callbacks can require additional reads.
                // Keep their scalar ordering and evidence resolution; do not promise a set-based budget.
                await FlushAsync();
                results[i] = await InspectCoreAsync(operation, request, cancellationToken);
                continue;
            }
            pending.Add((i, operation, request));
            if (pending.Count == IdempotencyInspectionBatch.MaxSize)
            {
                await FlushAsync();
            }
        }
        await FlushAsync();
        return results;
    }

    private async Task<IdempotencyInspection<TResult>> InspectCoreAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        BusinessIdempotencyRequest request, CancellationToken cancellationToken) where TResult : Result
    {
        cancellationToken.ThrowIfCancellationRequested();
        Record("inspect_attempt");
        BusinessIdempotencyResult receipt = await store.InspectAsync(request, cancellationToken);
        return await ResolveInspectionAsync(operation, request, receipt, cancellationToken);
    }

    private async Task<IdempotencyInspection<TResult>> ResolveInspectionAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        BusinessIdempotencyRequest request, BusinessIdempotencyResult receipt, CancellationToken cancellationToken) where TResult : Result
    {
        cancellationToken.ThrowIfCancellationRequested();
        RecordInspection(receipt);
        if (receipt.Status == BusinessIdempotencyStatus.Available)
        {
            TResult? domainHistory = operation.Available is null ? null : await operation.Available(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (domainHistory is null)
            {
                return new(IdempotencyInspectionStatus.Available, null, operation.Failure);
            }
            Record(domainHistory.IsSuccess ? "inspect_domain_history_replay" : "inspect_domain_history_rejected");
            return new(domainHistory.IsSuccess ? IdempotencyInspectionStatus.Replay : IdempotencyInspectionStatus.Conflict,
                domainHistory, operation.Failure, true);
        }
        return await ResolveReplayAsync(operation, request.Identity.OperationName, receipt, cancellationToken);
    }

    private async Task<IdempotencyInspection<TResult>> ResolveReplayAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        string operationName, BusinessIdempotencyResult receipt, CancellationToken cancellationToken) where TResult : Result
    {
        if (receipt.Status == BusinessIdempotencyStatus.Replay)
        {
            TResult? restored = await operation.Replay(receipt, Record, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new(restored?.IsSuccess == true ? IdempotencyInspectionStatus.Replay : IdempotencyInspectionStatus.InvalidEvidence,
                restored ?? operation.Failure(policy.Conflict(operationName)), operation.Failure, true);
        }
        bool conflict = receipt.Status == BusinessIdempotencyStatus.Conflict;
        IdempotencyInspectionStatus incomplete = receipt.InvalidEvidence ? IdempotencyInspectionStatus.InvalidEvidence : IdempotencyInspectionStatus.Incomplete;
        return new(conflict ? IdempotencyInspectionStatus.Conflict : incomplete,
            operation.Failure(policy.Conflict(operationName)), operation.Failure, conflict);
    }

    public Task<TResult> ExecuteAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        Func<CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken) where TResult : Result =>
        ExecuteAsync(operation, (_, ct) => stage(ct), cancellationToken);

    public Task<TResult> ExecuteAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        Func<IIdempotencyReservationScope<TModule>, CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken) where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(stage);
        cancellationToken.ThrowIfCancellationRequested();
        return IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical) ? ExecuteCoreAsync(Prepare(operation.Operation, canonical), operation, stage, cancellationToken) : Task.FromResult(operation.Failure(policy.KeyRequired));
    }

    public async Task<TResult> ExecuteAsync<TResult, TPrepared>(IdempotencyExecution<TModule, TResult> operation,
        IdempotencyPreflightPlan<TModule, TResult> preflight,
        Func<IdempotencyPreparationContext, CancellationToken, Task<IdempotencyPreparation<TPrepared>>> prepare,
        Func<TPrepared, IdempotencyReservedMutation<TModule, TResult>, CancellationToken, Task<TResult>> executeInTransaction,
        CancellationToken cancellationToken) where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(preflight);
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(executeInTransaction);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical))
        {
            return operation.Failure(policy.KeyRequired);
        }
        if (preflight.Secondary is { } secondary && !IdempotencyKey.TryCreate(secondary.Operation.Key, out _))
        {
            return operation.Failure(policy.KeyRequired);
        }
        BusinessIdempotencyRequest request = Prepare(operation.Operation, canonical);
        IdempotencyInspection<TResult> inspected = await InspectCoreAsync(operation, request, cancellationToken);
        if (inspected.HasResult)
        {
            return inspected.Result;
        }

        var context = new IdempotencyPreparationContext(preflight.Secondary is null ? null : async ct =>
            await IsSecondaryClaimedAsync(preflight.Secondary, ct)
                ? Result.Failure(policy.Conflict(request.Identity.OperationName)) : Result.Success());
        IdempotencyPreparation<TPrepared> prepared;
        long started = Stopwatch.GetTimestamp();
        try
        {
            prepared = await prepare(context, cancellationToken);
            await context.SealAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            await context.AbortAsync();
            BusinessIdempotencyDiagnostics.RecordPreparationDuration(Module, started);
        }
        if (prepared.Outcome.IsFailure)
        {
            return await RecheckAsync(operation, request, preflight, prepared.Outcome.Error, prepared.Recheck, cancellationToken);
        }

        // All dependency work has finished; the caller owns the transaction around the bound core.
        // The delegate may be invoked again only by the existing transaction owner's sequential deadlock retry.
        int active = 1;
        int running = 0;
        int attempted = 0;
        async Task<TResult> ReserveAsync(Func<IIdempotencyReservationScope<TModule>, CancellationToken, Task<TResult>> mutate, CancellationToken token)
        {
            if (Volatile.Read(ref active) != 1 || Interlocked.Exchange(ref running, 1) != 0)
            {
                throw new InvalidOperationException("The bound reservation must be awaited inside its transaction owner.");
            }
            try
            {
                Interlocked.Increment(ref attempted);
                return await ExecuteCoreAsync(request, operation, mutate, token);
            }
            finally
            {
                Volatile.Write(ref running, 0);
            }
        }

        TResult result;
        try
        {
            result = await executeInTransaction(prepared.Outcome.Value, ReserveAsync, cancellationToken);
            if (Volatile.Read(ref running) != 0 || (result.IsSuccess && Volatile.Read(ref attempted) == 0))
            {
                throw new InvalidOperationException("The transaction owner must await the authoritative reservation before returning success.");
            }
        }
        finally
        {
            Volatile.Write(ref active, 0);
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (result.IsSuccess || preflight.AfterTransaction is null)
        {
            return result;
        }
        IdempotencyRecheckMode recheck = preflight.AfterTransaction(result);
        return recheck == IdempotencyRecheckMode.None ? result
            : await RecheckAsync(operation, request, preflight, result.Error, recheck, cancellationToken);
    }

    private async Task<bool> IsSecondaryClaimedAsync(IdempotencyExecution<TModule, Result> secondary, CancellationToken ct)
    {
        IdempotencyInspection<Result> inspection = await InspectAsync(secondary, ct);
        if (inspection.HasResult)
        {
            Record("secondary_inspection_claimed");
        }
        return inspection.HasResult;
    }

    private async Task<TResult> RecheckAsync<TResult>(IdempotencyExecution<TModule, TResult> operation, BusinessIdempotencyRequest request,
        IdempotencyPreflightPlan<TModule, TResult> preflight, Error originalError, IdempotencyRecheckMode recheck, CancellationToken ct) where TResult : Result
    {
        ct.ThrowIfCancellationRequested();
        if (recheck == IdempotencyRecheckMode.None)
        {
            return operation.Failure(originalError);
        }
        if (recheck is not (IdempotencyRecheckMode.CommittedPrimary or IdempotencyRecheckMode.PrimaryEvidence or IdempotencyRecheckMode.PrimaryAndSecondaryEvidence))
        {
            throw new InvalidOperationException("Unknown failure recheck mode.");
        }
        Record("recheck_attempt");
        bool secondaryClaimed = recheck == IdempotencyRecheckMode.PrimaryAndSecondaryEvidence
            && await IsSecondaryClaimedAsync(preflight.Secondary ?? throw new InvalidOperationException("An independent secondary definition is required."), ct);
        IdempotencyInspection<TResult> inspection = await InspectCoreAsync(operation, request, ct);
        bool hasPrimary = recheck == IdempotencyRecheckMode.CommittedPrimary ? inspection.HasRecheckOutcome : inspection.HasResult;
        if (!hasPrimary && !secondaryClaimed)
        {
            Record("recheck_miss");
            return operation.Failure(originalError);
        }
        if (preflight.AuthorizeRecheck is { } authorize)
        {
            Result authorized = await authorize(ct);
            ct.ThrowIfCancellationRequested();
            if (authorized.IsFailure)
            {
                Record("recheck_unauthorized");
                return operation.Failure(authorized.Error);
            }
        }

        TResult result = hasPrimary ? inspection.Result : operation.Failure(policy.Conflict(request.Identity.OperationName));
        Record(result.IsSuccess ? "recheck_replay" : "recheck_conflict");
        return result;
    }
    public async Task<IdempotencyBatchResult<TResult>> ExecuteAsync<TResult>(IdempotencyExecution<TModule, TResult> operation,
        IdempotencyBatch<TModule> batch, Func<CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken) where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(stage);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical))
        {
            return new(operation.Failure(policy.KeyRequired), false);
        }
        BusinessIdempotencyRequest request = Prepare(operation.Operation, canonical);
        if (request.HistoricalIdentity is not null || request.RecordId is not null || operation.Available is not null || operation.OnReplay is not null)
        {
            throw new InvalidOperationException("Batch items require simple independently keyed operation definitions.");
        }

        batch.Enter(store.GetOwningTransactionId());
        try
        {
            if (batch.TryGet(request, out BusinessIdempotencyResult? staged))
            {
                TResult result = (await ResolveReplayAsync(operation, request.Identity.OperationName, staged!, cancellationToken)).Result;
                return new(result, result.IsSuccess);
            }
            TResult outcome = await ExecuteCoreAsync(request, operation, (_, ct) => stage(ct), cancellationToken, batch);
            return new(outcome, outcome.IsSuccess && batch.TryGet(request, out _));
        }
        finally
        {
            batch.Exit();
        }
    }

    public async Task ExecuteBatchAsync<TResult>(
        IReadOnlyList<IdempotencyExecution<TModule, TResult>> operations,
        Func<int, CancellationToken, Task<TResult>> stage,
        Action<int, IdempotencyBatchResult<TResult>> observe,
        CancellationToken cancellationToken) where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(observe);
        cancellationToken.ThrowIfCancellationRequested();
        if (operations.Count == 0)
        {
            return;
        }

        var batch = new IdempotencyBatch<TModule>();
        Guid owner = store.GetOwningTransactionId();
        batch.Enter(owner);
        try
        {
            var pending = new List<(int Index, BusinessIdempotencyRequest Request)>(IdempotencyInspectionBatch.MaxSize);

            async Task FlushAsync()
            {
                if (pending.Count == 0)
                {
                    return;
                }
                RequireOwner();
                IReadOnlyList<BusinessIdempotencyResult?> reservations =
                    await store.ReserveBatchAsync(pending.Select(item => item.Request).ToArray(), cancellationToken);
                if (reservations.Count != pending.Count)
                {
                    throw new InvalidOperationException("Reservation batch returned an invalid result count.");
                }

                for (int i = 0; i < pending.Count; i++)
                {
                    RequireOwner();
                    (int index, BusinessIdempotencyRequest request) = pending[i];
                    IdempotencyExecution<TModule, TResult> operation = operations[index];
                    TResult outcome = batch.TryGet(request, out BusinessIdempotencyResult? staged)
                        ? (await ResolveReplayAsync(operation, request.Identity.OperationName, staged!, cancellationToken)).Result
                        : await ExecuteCoreAsync(request, operation, (_, ct) => stage(index, ct),
                            cancellationToken, batch, reservations[i]);
                    RequireOwner();
                    observe(index, new(outcome, outcome.IsSuccess && batch.TryGet(request, out _)));
                }
                pending.Clear();
            }

            for (int index = 0; index < operations.Count; index++)
            {
                RequireOwner();
                IdempotencyExecution<TModule, TResult> operation = operations[index];
                ArgumentNullException.ThrowIfNull(operation);
                if (!IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical))
                {
                    await FlushAsync();
                    observe(index, new(operation.Failure(policy.KeyRequired), false));
                    continue;
                }

                BusinessIdempotencyRequest request = Prepare(operation.Operation, canonical);
                if (request.HistoricalIdentity is not null || request.RecordId is not null
                    || operation.Available is not null || operation.OnReplay is not null || operation.RequiresScalarInspection)
                {
                    throw new InvalidOperationException("Batch items require simple independently keyed operation definitions.");
                }

                pending.Add((index, request));
                if (pending.Count == IdempotencyInspectionBatch.MaxSize)
                {
                    await FlushAsync();
                }
            }
            await FlushAsync();
        }
        finally
        {
            batch.Exit();
        }

        void RequireOwner()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (store.GetOwningTransactionId() != owner)
            {
                throw new InvalidOperationException("An idempotency batch belongs to one transaction attempt.");
            }
        }
    }

    public Task<Result<Guid>> ExecuteResourceOrReleaseAsync(IdempotencyExecution<TModule, Result<Guid>> operation,
        Func<CancellationToken, Task<Result<Guid>>> stage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(stage);
        cancellationToken.ThrowIfCancellationRequested();
        return IdempotencyKey.TryCreate(operation.Operation.Key, out IdempotencyKey? canonical)
            ? ExecuteCoreAsync(Prepare(operation.Operation, canonical), operation, (_, ct) => stage(ct), cancellationToken, allowEmptyResource: true)
            : Task.FromResult(operation.Failure(policy.KeyRequired));
    }

    private async Task<TResult> ExecuteCoreAsync<TResult>(BusinessIdempotencyRequest request, IdempotencyExecution<TModule, TResult> operation,
        Func<IIdempotencyReservationScope<TModule>, CancellationToken, Task<TResult>> stage, CancellationToken cancellationToken, IdempotencyBatch<TModule>? batch = null, BusinessIdempotencyResult? prepared = null, bool allowEmptyResource = false) where TResult : Result
    {
        long started = Stopwatch.GetTimestamp();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Record("reserve_attempt");
            BusinessIdempotencyResult primary = prepared ?? await store.ReserveAsync(request, cancellationToken);
            if (primary.Status != BusinessIdempotencyStatus.Reserved)
            {
                if (batch is not null && primary.Status == BusinessIdempotencyStatus.Incomplete
                    && primary.StagedIdentity is { } resolvedIdentity && batch.TryGetResolved(request, resolvedIdentity, out BusinessIdempotencyResult? staged))
                {
                    Record("batch_staged_replay");
                    return (await ResolveReplayAsync(operation, request.Identity.OperationName, staged!, cancellationToken)).Result;
                }
                if (primary.Status != BusinessIdempotencyStatus.Replay)
                {
                    Record(primary.Status == BusinessIdempotencyStatus.Incomplete ? "incomplete" : "conflict");
                }
                IdempotencyInspection<TResult> resolved = await ResolveReplayAsync(operation, request.Identity.OperationName, primary, cancellationToken);
                TResult replayed = resolved.Result;
                if (primary.Status == BusinessIdempotencyStatus.Replay)
                {
                    Record(replayed.IsSuccess ? "replay" : "replay_rejected");
                    if (replayed.IsSuccess)
                    {
                        operation.OnReplay?.Invoke();
                        if (primary.IsLegacyReplay)
                        {
                            Record("legacy_replay");
                        }
                    }
                }
                return replayed;
            }

            Record("reserved");
            var scope = new ReservationScope(store, policy, Prepare, primary);
            try
            {
                TResult result = await stage(scope, cancellationToken);
                await scope.SealAsync();
                if (result.IsFailure)
                {
                    if (batch is not null)
                    {
                        await store.ReleaseFailedBatchItemAsync(primary, cancellationToken);
                    }
                    return result;
                }
                if (scope.Error is { } error)
                {
                    return operation.Failure(error);
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (allowEmptyResource && result is Result<Guid> { Value: var id } && id == Guid.Empty)
                {
                    if (scope.Owned.Count != 1 || batch is not null)
                    {
                        throw new InvalidOperationException("Optional resource completion requires a single owned reservation.");
                    }
                    await store.ReleaseFailedBatchItemAsync(primary, cancellationToken);
                    Record("optional_resource_released");
                    return result;
                }
                IdempotencyCompletion primaryCompletion = operation.Complete(result, scope.ResourceId, scope.CompletionTime ?? clock.UtcNow, Record);
                (BusinessIdempotencyResult Reservation, IdempotencyCompletion Completion)[] completions = scope.Owned.Select(owned => (owned.Reservation,
                    Completion: PrepareAdditionalCompletion(owned, primaryCompletion))).ToArray();
                cancellationToken.ThrowIfCancellationRequested();
                foreach ((BusinessIdempotencyResult reservation, IdempotencyCompletion completion) in completions)
                {
                    store.CompleteVersioned(reservation, completion);
                }
                batch?.Add(request, primaryCompletion);
                Record("completion_staged");
                return result;
            }
            finally
            {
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
            case BusinessIdempotencyStatus.Available:
                Record("inspect_miss");
                break;
            case BusinessIdempotencyStatus.Replay:
                Record(result.IsLegacyReplay ? "inspect_legacy_replay" : "inspect_replay");
                break;
            case BusinessIdempotencyStatus.Conflict:
                Record("inspect_conflict");
                break;
            case BusinessIdempotencyStatus.Incomplete:
                Record(result.InvalidEvidence ? "inspect_invalid_evidence" : "inspect_incomplete");
                break;
        }
    }

    private static IdempotencyCompletion PrepareAdditionalCompletion(OwnedReservation owned, IdempotencyCompletion primary) =>
        owned.Definition is { } definition
            ? definition.Complete(Result.Success(), null, primary.CompletedUtc, Record)
            : owned.Completion?.CompleteAt(primary.CompletedUtc) ?? primary;

    private sealed record OwnedReservation(BusinessIdempotencyResult Reservation, IdempotencySecondaryCompletion? Completion = null,
        IdempotencyExecution<TModule, Result>? Definition = null);

    private sealed class ReservationScope(IBusinessIdempotencyStore<TModule> store, IIdempotencyPolicy<TModule> policy,
        Func<IdempotencyOperation<TModule>, IdempotencyKey, BusinessIdempotencyRequest> prepare, BusinessIdempotencyResult primary) : IIdempotencyReservationScope<TModule>
    {
        private readonly object gate = new();
        private bool active = true;
        private Task<Result>? pending;
        public List<OwnedReservation> Owned { get; } = [new(primary)];
        public Error? Error { get; private set; }
        public Guid? ResourceId { get; private set; }
        public DateTime? CompletionTime { get; private set; }

        public void SetResourceReference(Guid resourceId)
        {
            lock (gate)
            {
                EnsureActive();
                if (resourceId == Guid.Empty || ResourceId.HasValue)
                {
                    throw new InvalidOperationException("Set one real resource reference during staging.");
                }
                ResourceId = resourceId;
            }
        }

        public void SetCompletionTime(DateTime businessTimestamp)
        {
            lock (gate)
            {
                EnsureActive();
                if (CompletionTime.HasValue)
                {
                    throw new InvalidOperationException("Set a business completion timestamp only once.");
                }
                CompletionTime = businessTimestamp;
            }
        }

        private void EnsureActive()
        {
            if (!active || pending?.IsCompletedSuccessfully == false)
            {
                throw new InvalidOperationException("Execution context can only be used sequentially inside the mutation.");
            }
        }

        public Task<Result> ReserveAdditionalAsync(IdempotencyExecution<TModule, Result> operation, CancellationToken cancellationToken) =>
            ReserveAsync(operation.Operation, null, operation, cancellationToken);

        public Task<Result> ReserveAdditionalAsync(IdempotencyOperation<TModule> operation, CancellationToken cancellationToken) =>
            ReserveAsync(operation, null, null, cancellationToken);

        public Task<Result> ReserveAdditionalAsync(IdempotencyOperation<TModule> operation, IdempotencySecondaryCompletion completion, CancellationToken cancellationToken) =>
            ReserveAsync(operation, completion, null, cancellationToken);

        private Task<Result> ReserveAsync(IdempotencyOperation<TModule> operation, IdempotencySecondaryCompletion? completion, IdempotencyExecution<TModule, Result>? definition, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                if (!active || pending?.IsCompletedSuccessfully == false)
                {
                    throw new InvalidOperationException("Additional reservations must be awaited sequentially inside their owning mutation.");
                }
                if (!IdempotencyKey.TryCreate(operation.Key, out IdempotencyKey? canonical))
                {
                    Error ??= policy.KeyRequired;
                    pending = Task.FromResult(Result.Failure(Error));
                    return pending;
                }
                pending = ReserveCoreAsync(prepare(operation, canonical), completion, definition, cancellationToken);
                return pending;
            }
        }

        private async Task<Result> ReserveCoreAsync(BusinessIdempotencyRequest request, IdempotencySecondaryCompletion? completion, IdempotencyExecution<TModule, Result>? definition, CancellationToken cancellationToken)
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
            Owned.Add(new(reservation, completion, definition));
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
