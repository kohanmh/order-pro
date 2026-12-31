using OrderPro.Modules.Finance.Domain.ReconciliationRuns;

namespace OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;

public sealed class ReconciliationIssue : Entity<Guid>
{
    private ReconciliationIssue()
    {
    }

    private ReconciliationIssue(
        Guid id,
        Guid runId,
        string scope,
        Guid resourceId,
        long cachedMinorUnits,
        long ledgerMinorUnits,
        long differenceMinorUnits)
        : base(id)
    {
        RunId = runId;
        Scope = scope;
        ResourceId = resourceId;
        CachedMinorUnits = cachedMinorUnits;
        LedgerMinorUnits = ledgerMinorUnits;
        DifferenceMinorUnits = differenceMinorUnits;
        Status = ReconciliationIssueStatus.Open;
    }

    public Guid RunId { get; private set; }
    public string Scope { get; private set; } = string.Empty;
    public Guid ResourceId { get; private set; }
    public long CachedMinorUnits { get; private set; }
    public long LedgerMinorUnits { get; private set; }
    public long DifferenceMinorUnits { get; private set; }
    public ReconciliationIssueStatus Status { get; private set; } = ReconciliationIssueStatus.Open;
    public Guid? AssignedTo { get; private set; }
    public Guid? AcknowledgedBy { get; private set; }
    public DateTime? AcknowledgedAtUtc { get; private set; }
    public Guid? ResolvedBy { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public string ResolutionNote { get; private set; } = string.Empty;
    public byte[] RowVersion { get; private set; } = [];

    public ReconciliationRun Run { get; private set; } = null!;

    internal static ReconciliationIssue Capture(
        Guid runId,
        string scope,
        Guid resourceId,
        long cached,
        long ledger,
        long difference) =>
        new(
            Guid.NewGuid(),
            runId,
            (scope ?? string.Empty).Trim(),
            resourceId,
            cached,
            ledger,
            difference);

    public Result Assign(Guid assigneeId)
    {
        if (assigneeId == Guid.Empty)
        {
            return Result.Failure(ReconciliationErrors.InvalidActor);
        }

        if (Status == ReconciliationIssueStatus.Resolved)
        {
            return Result.Failure(ReconciliationErrors.AlreadyResolved);
        }

        AssignedTo = assigneeId;
        return Result.Success();
    }

    public Result Acknowledge(Guid actorId, string? note, DateTime now)
    {
        if (actorId == Guid.Empty)
        {
            return Result.Failure(ReconciliationErrors.InvalidActor);
        }

        if (Status == ReconciliationIssueStatus.Resolved)
        {
            return Result.Failure(ReconciliationErrors.AlreadyResolved);
        }

        Status = ReconciliationIssueStatus.Acknowledged;
        AcknowledgedBy = actorId;
        AcknowledgedAtUtc = now;
        AssignedTo ??= actorId;
        if (!string.IsNullOrWhiteSpace(note))
        {
            ResolutionNote = note.Trim();
        }

        return Result.Success();
    }

    public Result Resolve(Guid actorId, string note, DateTime now)
    {
        if (actorId == Guid.Empty)
        {
            return Result.Failure(ReconciliationErrors.InvalidActor);
        }

        if (Status == ReconciliationIssueStatus.Resolved)
        {
            return Result.Failure(ReconciliationErrors.AlreadyResolved);
        }

        string trimmed = (note ?? string.Empty).Trim();
        if (trimmed.Length is 0 or > 2000)
        {
            return Result.Failure(ReconciliationErrors.InvalidNote);
        }

        Status = ReconciliationIssueStatus.Resolved;
        ResolvedBy = actorId;
        ResolvedAtUtc = now;
        AcknowledgedBy ??= actorId;
        AcknowledgedAtUtc ??= now;
        AssignedTo ??= actorId;
        ResolutionNote = trimmed;
        return Result.Success();
    }
}
