using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// One batch instance per owning transaction attempt. Staged replay is not durable
// until the owner commits; never share a batch across attempts, scopes or transactions.
public sealed class IdempotencyBatch<TModule>
{
    private readonly Dictionary<IdempotencyIdentity, (string Fingerprint, BusinessIdempotencyResult Receipt)> staged = [];
    private Guid? transactionId;
    private int active;

    public Type OwnerModule => typeof(TModule);

    internal void Enter(Guid currentTransaction)
    {
        if (Interlocked.Exchange(ref active, 1) != 0)
        {
            throw new InvalidOperationException("Batch items must be executed sequentially.");
        }
        if (transactionId is Guid previous && previous != currentTransaction)
        {
            Exit();
            throw new InvalidOperationException("An idempotency batch belongs to one transaction attempt.");
        }
        transactionId = currentTransaction;
    }

    internal void Exit() => Volatile.Write(ref active, 0);

    internal bool TryGet(BusinessIdempotencyRequest request, out BusinessIdempotencyResult? receipt)
    {
        if (!staged.TryGetValue(request.Identity, out (string Fingerprint, BusinessIdempotencyResult Receipt) existing))
        {
            receipt = null;
            return false;
        }
        receipt = BusinessIdempotencyFingerprint.MatchesApproved(existing.Fingerprint, request.Fingerprint, request.CompatibleFingerprints)
            ? existing.Receipt : new(BusinessIdempotencyStatus.Conflict);
        return true;
    }

    internal bool TryGetResolved(BusinessIdempotencyRequest request, IdempotencyIdentity resolved, out BusinessIdempotencyResult? receipt)
    {
        if (!TryGet(request with { Identity = resolved }, out receipt))
        {
            return false;
        }
        if (receipt?.Status == BusinessIdempotencyStatus.Replay)
        {
            staged.TryAdd(request.Identity, staged[resolved]);
        }
        return true;
    }

    internal void Add(BusinessIdempotencyRequest request, IdempotencyCompletion completion) =>
        staged.Add(request.Identity, (request.Fingerprint,
            new(BusinessIdempotencyStatus.Replay, completion.ResourceId, completion.Payload) { ResultVersion = completion.ResultVersion }));
}

public readonly record struct IdempotencyBatchResult<TResult>(TResult Outcome, bool RequiresCommit) where TResult : Result;
