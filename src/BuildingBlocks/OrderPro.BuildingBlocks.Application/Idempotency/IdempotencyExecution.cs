using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// One typed execution definition, composed from the existing result storage strategies.
// Only BuildingBlocks can access the technical evidence, raw receipt or completion delegates.
public sealed class IdempotencyExecution<TModule, TResult> where TResult : Result
{
    internal IdempotencyExecution(IdempotencyOperation<TModule> operation,
        Func<TResult, Guid?, DateTime, Action<string>, IdempotencyCompletion> complete,
        Func<BusinessIdempotencyResult, Action<string>, CancellationToken, Task<TResult?>> replay,
        Func<Error, TResult> failure, Func<CancellationToken, Task<TResult?>>? available = null,
        Action? onReplay = null, bool requiresScalarInspection = false)
    {
        Operation = operation ?? throw new ArgumentNullException(nameof(operation));
        Complete = complete;
        Replay = replay;
        Failure = failure;
        Available = available;
        OnReplay = onReplay;
        RequiresScalarInspection = requiresScalarInspection;
    }

    internal IdempotencyOperation<TModule> Operation { get; }
    internal Func<TResult, Guid?, DateTime, Action<string>, IdempotencyCompletion> Complete { get; }
    internal Func<BusinessIdempotencyResult, Action<string>, CancellationToken, Task<TResult?>> Replay { get; }
    internal Func<Error, TResult> Failure { get; }
    internal Func<CancellationToken, Task<TResult?>>? Available { get; }
    internal Action? OnReplay { get; }
    internal bool RequiresScalarInspection { get; }
}

public static class IdempotencyExecution<TModule>
{
    public static IdempotencyExecution<TModule, Result<Guid>> Resource(IdempotencyOperation<TModule> operation, Action? onReplay = null) =>
        TypedCore(operation, IdempotencyStorage.LegacyResourceReference(), onReplay);

    public static IdempotencyExecution<TModule, Result<TResponse>> Typed<TResponse>(IdempotencyOperation<TModule> operation, IdempotencyStorage<TResponse> storage) =>
        TypedCore(operation, storage, null);

    private static IdempotencyExecution<TModule, Result<TResponse>> TypedCore<TResponse>(IdempotencyOperation<TModule> operation, IdempotencyStorage<TResponse> storage, Action? onReplay)
    {
        ArgumentNullException.ThrowIfNull(storage);
        return new(operation, (result, resource, timestamp, record) => storage.Complete(result.Value, timestamp, resource, record),
            async (receipt, record, ct) =>
            {
                StorageRead<TResponse> restored = await storage.ReadAsync(receipt, record, ct);
                if (restored.Failure is null && restored.Value is not null)
                {
                    if (receipt.ResultVersion != storage.CurrentVersion)
                    {
                        record("legacy_response_replay");
                    }
                    return Result.Success(restored.Value);
                }
                record(restored.Failure ?? "invalid_completion_evidence");
                return null;
            }, Result.Failure<TResponse>, onReplay: onReplay, requiresScalarInspection: storage.RequiresScalarInspection);
    }

    // A void business result may still require an existing real resource receipt. A declared resource is
    // authoritative; if the result determines it only after staging, use context.SetResourceReference.
    public static IdempotencyExecution<TModule, Result> Receipt(IdempotencyOperation<TModule> operation, IdempotencyReceiptStorage storage, Guid? resourceId = null)
    {
        int version = storage switch
        {
            IdempotencyReceiptStorage.ResourceReference => IdempotencyCompletion.LegacyResourceVersion,
            IdempotencyReceiptStorage.NoResponse when resourceId is null => IdempotencyCompletion.NoResponseVersion,
            _ => throw new ArgumentOutOfRangeException(nameof(storage))
        };

        return new(operation, (_, dynamicResource, timestamp, record) =>
            {
                if (version == IdempotencyCompletion.NoResponseVersion && dynamicResource is null)
                {
                    record("no_response_staged");
                    return IdempotencyCompletion.WithoutResponse(timestamp);
                }
                if (version == IdempotencyCompletion.LegacyResourceVersion)
                {
                    Guid id = ResolveResource(resourceId, dynamicResource);
                    record("resource_reference_staged");
                    return IdempotencyCompletion.ForResource(id, timestamp);
                }
                throw new InvalidOperationException("Completion evidence does not match the selected storage policy.");
            },
            (receipt, record, _) =>
            {
                if (receipt.ResultVersion == version && IdempotencyCompletion.HasEvidence(receipt.ResourceId, receipt.Payload, version)
                    && (resourceId is null || receipt.ResourceId == resourceId))
                {
                    return Task.FromResult<Result?>(Result.Success());
                }
                record("incompatible_storage_strategy");
                return Task.FromResult<Result?>(null);
            }, Result.Failure);
    }

    // Advanced legacy business reference: historical store data may predate any receipt.
    // The preflight callback is only used for an available key; reservation remains authoritative.
    // TResponse binds the original business replay contract. The legacy stage itself returns Result (no payload).
    public static IdempotencyExecution<TModule, Result> BusinessReference<TResponse>(IdempotencyOperation<TModule> operation, Guid resourceId,
        Func<Guid, CancellationToken, Task<Result<TResponse>>> read, Func<CancellationToken, Task<Result<TResponse>?>>? whenAvailable = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (resourceId == Guid.Empty)
        {
            throw new ArgumentException("A declared business reference must be real.", nameof(resourceId));
        }
        return new(operation, (_, supplied, timestamp, record) =>
            {
                Guid id = ResolveResource(resourceId, supplied);
                record("business_reference_staged");
                return IdempotencyCompletion.ForResource(id, timestamp);
            },
            async (receipt, record, ct) =>
            {
                if (receipt.ResultVersion != IdempotencyCompletion.LegacyResourceVersion || receipt.ResourceId != resourceId)
                {
                    record("invalid_completion_evidence");
                    return null;
                }
                Result<TResponse> result = await read(resourceId, ct);
                if (result.IsSuccess)
                {
                    record("business_reference_replay");
                }
                return result;
            }, Result.Failure, whenAvailable is null ? null : async ct => await whenAvailable(ct), requiresScalarInspection: true);
    }

    private static Guid ResolveResource(Guid? declared, Guid? supplied)
    {
        if (declared.HasValue && supplied.HasValue && declared != supplied)
        {
            throw new InvalidOperationException("Completion resource does not match the declared reference.");
        }
        return (declared ?? supplied) is Guid id && id != Guid.Empty
            ? id : throw new InvalidOperationException("Successful mutation requires a real resource reference.");
    }
}
