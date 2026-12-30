using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public enum IdempotencyInspectionStatus { Available, Replay, Conflict, Incomplete, InvalidEvidence }

public sealed class IdempotencyInspection<TResult> where TResult : Result
{
    private readonly TResult? outcome;
    private readonly Func<Error, TResult> failure;

    internal IdempotencyInspection(IdempotencyInspectionStatus status, TResult? outcome, Func<Error, TResult> failure, bool useOutcomeOnRecheck = false)
    {
        Status = status;
        this.outcome = outcome;
        this.failure = failure;
        HasRecheckOutcome = useOutcomeOnRecheck;
    }

    public IdempotencyInspectionStatus Status { get; }
    public bool HasResult => outcome is not null;
    internal bool HasRecheckOutcome { get; }
    public TResult Result => outcome ?? throw new InvalidOperationException("An available operation has no recorded outcome.");

    // Preserve the established recheck rule: a real replay or conflict supersedes the original
    // dependency error; an unfinished receipt or available key does not.
    public TResult AfterFailure(Error originalError) => HasRecheckOutcome ? Result : failure(originalError);
}
