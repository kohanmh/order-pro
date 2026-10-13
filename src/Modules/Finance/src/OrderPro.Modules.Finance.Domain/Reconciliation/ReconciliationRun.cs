using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Domain.Reconciliation;

public enum ReconciliationIssueStatus
{
    Open,
    Acknowledged,
    Resolved
}

public static class ReconciliationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Reconciliation.NotFound", "Reconciliation run was not found");

    public static readonly Error IssueNotFound =
        Error.NotFound("Reconciliation.IssueNotFound", "Reconciliation issue was not found");

    public static readonly Error InvalidActor =
        Error.Problem("Reconciliation.InvalidActor", "Actor is required");

    public static readonly Error InvalidNote =
        Error.Problem("Reconciliation.InvalidNote", "Resolution note is required");

    public static readonly Error AlreadyResolved =
        Error.Problem("Reconciliation.AlreadyResolved", "Issue is already resolved");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Reconciliation.InvalidRowVersion", "Invalid row version");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("Reconciliation.ConcurrencyConflict", "Row version changed");

    public static readonly Error WriteConflict =
        Error.Conflict("Reconciliation.WriteConflict", "A concurrent finance write was detected");
}

public sealed class ReconciliationRun : Entity
{
    private readonly List<ReconciliationIssue> _issues = [];

    private ReconciliationRun()
    {
    }

    public Guid Id { get; private set; }
    public Guid StartedBy { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime CompletedAtUtc { get; private set; }
    public int AccountsChecked { get; private set; }
    public int WalletsChecked { get; private set; }
    public int InvoicesChecked { get; private set; }
    public int IssueCount { get; private set; }

    public IReadOnlyCollection<ReconciliationIssue> Issues => _issues.AsReadOnly();

    public static Result<ReconciliationRun> Create(
        Guid startedBy,
        DateTime startedAtUtc,
        DateTime completedAtUtc,
        int accountsChecked,
        int walletsChecked,
        int invoicesChecked,
        IReadOnlyList<(string Scope, Guid ResourceId, long Cached, long Ledger, long Difference)> issues)
    {
        if (startedBy == Guid.Empty)
        {
            return Result.Failure<ReconciliationRun>(ReconciliationErrors.InvalidActor);
        }

        var run = new ReconciliationRun
        {
            Id = Guid.NewGuid(),
            StartedBy = startedBy,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            AccountsChecked = Math.Max(0, accountsChecked),
            WalletsChecked = Math.Max(0, walletsChecked),
            InvoicesChecked = Math.Max(0, invoicesChecked),
            IssueCount = issues.Count
        };

        foreach ((string scope, Guid resourceId, long cached, long ledger, long difference) in issues)
        {
            run._issues.Add(ReconciliationIssue.Capture(
                run.Id,
                scope,
                resourceId,
                cached,
                ledger,
                difference));
        }

        return run;
    }

    public Result AcknowledgeIssue(Guid issueId, Guid actorId, string? note, DateTime now)
    {
        ReconciliationIssue? issue = _issues.SingleOrDefault(x => x.Id == issueId);
        return issue is null
            ? Result.Failure(ReconciliationErrors.IssueNotFound)
            : issue.Acknowledge(actorId, note, now);
    }

    public Result ResolveIssue(Guid issueId, Guid actorId, string note, DateTime now)
    {
        ReconciliationIssue? issue = _issues.SingleOrDefault(x => x.Id == issueId);
        return issue is null
            ? Result.Failure(ReconciliationErrors.IssueNotFound)
            : issue.Resolve(actorId, note, now);
    }

    public Result AssignIssue(Guid issueId, Guid assigneeId)
    {
        ReconciliationIssue? issue = _issues.SingleOrDefault(x => x.Id == issueId);
        return issue is null
            ? Result.Failure(ReconciliationErrors.IssueNotFound)
            : issue.Assign(assigneeId);
    }
}

public sealed class ReconciliationIssue : Entity
{
    private ReconciliationIssue()
    {
    }

    public Guid Id { get; private set; }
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
        new()
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            Scope = (scope ?? string.Empty).Trim(),
            ResourceId = resourceId,
            CachedMinorUnits = cached,
            LedgerMinorUnits = ledger,
            DifferenceMinorUnits = difference,
            Status = ReconciliationIssueStatus.Open
        };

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

public interface IReconciliationRunRepository
{
    Task<ReconciliationRun?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ReconciliationRun?> GetByIssueIdAsync(Guid issueId, CancellationToken cancellationToken = default);

    void Insert(ReconciliationRun run);

    void SetOriginalRowVersion(ReconciliationIssue issue, byte[] rowVersion);
}
