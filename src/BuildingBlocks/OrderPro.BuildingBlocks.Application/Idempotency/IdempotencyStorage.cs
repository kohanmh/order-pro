using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// Explicit, immutable per-operation storage. The existing ResultVersion identifies the operation's
// declared wire contract; no runtime type name or global per-DTO version allocation is persisted.
public static class IdempotencyStorage
{
    public static IdempotencyReceiptStorage NoResponse() => IdempotencyReceiptStorage.NoResponse;
    public static IdempotencyReceiptStorage ResourceReceipt() => IdempotencyReceiptStorage.ResourceReference;

    public static IdempotencyStorage<Guid> ResourceReference() => ResourceReferenceCore(false);

    internal static IdempotencyStorage<Guid> LegacyResourceReference() => ResourceReferenceCore(true);

    private static IdempotencyStorage<Guid> ResourceReferenceCore(bool allowHistoricalPayload) => new([IdempotencyCompletion.LegacyResourceVersion], id => id == Guid.Empty ? "invalid_completion_evidence" : null,
        (value, timestamp, resource, record) =>
        {
            if (value == Guid.Empty || resource is Guid supplied && supplied != value)
            {
                record("invalid_completion_evidence");
                throw new InvalidOperationException("Resource reference requires the actual response identifier.");
            }
            record("resource_reference_staged");
            return IdempotencyCompletion.ForResource(value, timestamp);
        },
        (receipt, _, _) => Task.FromResult(receipt.ResourceId is Guid id && id != Guid.Empty && (allowHistoricalPayload || receipt.Payload is null)
            ? new StorageRead<Guid>(id, null) : new StorageRead<Guid>(Guid.Empty, "invalid_completion_evidence")));

    // Non-Guid resource IDs use a declared typed snapshot version rather than manufacturing a GUID.
    public static IdempotencyStorage<TId> ResourceReference<TId>(IdempotencyResponse<TId> identifier, int? payloadLimit = null) =>
        SnapshotCore(identifier, payloadLimit, "resource_reference");

    public static IdempotencyStorage<TResponse> Snapshot<TResponse>(IdempotencyResponse<TResponse> response, int? payloadLimit = null) =>
        SnapshotCore(response, payloadLimit, "full_snapshot");

    private static IdempotencyStorage<TResponse> SnapshotCore<TResponse>(IdempotencyResponse<TResponse> response, int? payloadLimit, string strategy)
    {
        ArgumentNullException.ThrowIfNull(response);
        int limit = IdempotencyPayloadPolicy.ResolveLimit(payloadLimit);
        return new(response.Versions, response.ValidateValue,
            (value, timestamp, resource, record) =>
            {
                IdempotencyCompletion completion = IdempotencyResponseSerializer.Serialize(response, value, timestamp, resource, record, limit, strategy);
                record(strategy + "_staged");
                return completion;
            },
            (receipt, _, _) =>
            {
                string? failure = IdempotencyResponseSerializer.Deserialize(response, receipt, out TResponse? value);
                return Task.FromResult(new StorageRead<TResponse>(value, failure));
            });
    }

    // Equivalence is required, not inferred from a smaller DTO. It must compare the original contractual result.
    public static IdempotencyStorage<TResponse> CompactSnapshot<TResponse, TSnapshot>(
        IdempotencyResponse<TResponse> response, IdempotencyResponse<TSnapshot> snapshot,
        Func<TResponse, TSnapshot> project, Func<TSnapshot, TResponse> reconstruct,
        Func<TResponse, TResponse, bool> equivalent, int? payloadLimit = null)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(reconstruct);
        ArgumentNullException.ThrowIfNull(equivalent);
        int limit = IdempotencyPayloadPolicy.ResolveLimit(payloadLimit);
        return new(snapshot.Versions, response.ValidateValue,
            (value, timestamp, resource, record) =>
            {
                EnsureValid(response, value, record);
                TSnapshot projected;
                try
                {
                    projected = project(value);
                }
                catch
                {
                    record("projection_failure");
                    throw;
                }
                IdempotencyCompletion completion = IdempotencyResponseSerializer.Serialize(snapshot, projected, timestamp, resource, record, limit, "compact_snapshot");
                // Validate the persisted representation, not just its pre-serialization object.
                if (snapshot.ReadSnapshot(snapshot.Version, completion.Payload!, out TSnapshot? stored) is not null || stored is null)
                {
                    record("invalid_completion_evidence");
                    throw new InvalidOperationException("Compact snapshot cannot be read from its declared contract.");
                }
                TResponse restored = Reconstruct(stored, reconstruct, record);
                EnsureValid(response, restored, record);
                if (!equivalent(value, restored))
                {
                    record("projection_failure");
                    throw new InvalidOperationException("Compact snapshot does not reproduce the original contractual result.");
                }
                record("compact_snapshot_staged");
                return completion;
            },
            (receipt, _, record) =>
            {
                string? failure = IdempotencyResponseSerializer.Deserialize(snapshot, receipt, out TSnapshot? stored);
                if (failure is not null || stored is null)
                {
                    return Task.FromResult(new StorageRead<TResponse>(default, failure ?? "invalid_completion_evidence"));
                }
                TResponse restored = Reconstruct(stored, reconstruct, record);
                return Task.FromResult(new StorageRead<TResponse>(restored, response.ValidateValue(restored)));
            });
    }

    // The owning operation must supply a stable, durable reference and an authorized reader of the ORIGINAL outcome.
    // The reader must not perform mutations or calls to external providers.
    public static IdempotencyStorage<TResponse> BusinessReference<TResponse>(IdempotencyResponse<TResponse> response,
        Func<TResponse, Guid> reference, Func<Guid, CancellationToken, Task<Result<TResponse>>> read)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(read);
        return new([IdempotencyCompletion.LegacyResourceVersion], response.ValidateValue,
            (value, timestamp, resource, record) =>
            {
                EnsureValid(response, value, record);
                Guid id = reference(value);
                if (id == Guid.Empty || resource is Guid supplied && supplied != id)
                {
                    record("invalid_completion_evidence");
                    throw new InvalidOperationException("Business reference requires valid immutable completion evidence.");
                }
                record("business_reference_staged");
                return IdempotencyCompletion.ForResource(id, timestamp);
            },
            async (receipt, ct, record) =>
            {
                if (receipt.ResourceId is not Guid id || id == Guid.Empty || receipt.Payload is not null)
                {
                    return new(default, "invalid_completion_evidence");
                }
                Result<TResponse> result = await read(id, ct);
                if (result.IsFailure || result.Value is null || reference(result.Value) != id)
                {
                    return new(default, "business_reference_missing");
                }
                string? failure = response.ValidateValue(result.Value);
                if (failure is null)
                {
                    record("business_reference_replay");
                }
                return new(result.Value, failure);
            });
    }

    private static void EnsureValid<T>(IdempotencyResponse<T> contract, T value, Action<string> record)
    {
        if (contract.ValidateValue(value) is { } failure)
        {
            record(failure);
            throw new InvalidOperationException("A completed result does not match its declared contract.");
        }
    }

    private static TResponse Reconstruct<TResponse, TSnapshot>(TSnapshot value, Func<TSnapshot, TResponse> reconstruct, Action<string> record)
    {
        try
        {
            return reconstruct(value);
        }
        catch
        {
            record("reconstruction_failure");
            throw;
        }
    }
}

public enum IdempotencyReceiptStorage { NoResponse, ResourceReference }

internal readonly record struct StorageRead<T>(T? Value, string? Failure);

public sealed class IdempotencyStorage<TResponse>
{
    private readonly HashSet<int> versions;
    private readonly Func<TResponse, string?> validateResponse;
    private readonly Func<TResponse, DateTime, Guid?, Action<string>, IdempotencyCompletion> complete;
    private readonly Func<BusinessIdempotencyResult, CancellationToken, Action<string>, Task<StorageRead<TResponse>>> replay;

    internal IdempotencyStorage(IEnumerable<int> versions, Func<TResponse, string?> validateResponse,
        Func<TResponse, DateTime, Guid?, Action<string>, IdempotencyCompletion> complete,
        Func<BusinessIdempotencyResult, CancellationToken, Action<string>, Task<StorageRead<TResponse>>> replay)
    {
        this.versions = [.. versions];
        this.validateResponse = validateResponse;
        CurrentVersion = this.versions.Max();
        this.complete = complete;
        this.replay = replay;
    }

    // An operation may change strategy only by explicitly registering the old policy.
    // No ambiguous versions, nor a fallback based on size or a failed reader.
    public IdempotencyStorage<TResponse> WithHistorical(IdempotencyStorage<TResponse> previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (previous.versions.Overlaps(versions) || previous.CurrentVersion >= CurrentVersion)
        {
            throw new ArgumentException("Historical storage versions must be distinct and earlier.", nameof(previous));
        }
        return new(versions.Concat(previous.versions), validateResponse, complete,
            async (receipt, ct, record) =>
            {
                if (!previous.versions.Contains(receipt.ResultVersion))
                {
                    return await replay(receipt, ct, record);
                }
                StorageRead<TResponse> restored = await previous.ReadAsync(receipt, record, ct);
                if (restored.Failure is not null || restored.Value is null)
                {
                    return restored;
                }
                return new(restored.Value, validateResponse(restored.Value));
            });
    }

    internal int CurrentVersion { get; }

    internal IdempotencyCompletion Complete(TResponse value, DateTime completedUtc, Guid? resourceId, Action<string> record) =>
        complete(value, completedUtc, resourceId, record);

    internal Task<StorageRead<TResponse>> ReadAsync(BusinessIdempotencyResult receipt, Action<string> record, CancellationToken ct) =>
        receipt.Status == BusinessIdempotencyStatus.Replay && versions.Contains(receipt.ResultVersion)
        && IdempotencyCompletion.HasEvidence(receipt.ResourceId, receipt.Payload, receipt.ResultVersion)
            ? replay(receipt, ct, record)
            : Task.FromResult(new StorageRead<TResponse>(default, "incompatible_storage_strategy"));
}
