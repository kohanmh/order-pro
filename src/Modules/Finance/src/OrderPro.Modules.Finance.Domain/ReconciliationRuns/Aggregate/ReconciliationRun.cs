using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
namespace OrderPro.Modules.Finance.Domain.ReconciliationRuns;

public sealed class ReconciliationRun : AggregateRoot<Guid>
{
    private readonly List<ReconciliationIssue> _issues = [];

    private ReconciliationRun()
    {
    }

    private ReconciliationRun(
        Guid id,
        Guid startedBy,
        DateTime startedAtUtc,
        DateTime completedAtUtc,
        int accountsChecked,
        int walletsChecked,
        int invoicesChecked,
        int issueCount)
        : base(id)
    {
        StartedBy = startedBy;
        StartedAtUtc = startedAtUtc;
        CompletedAtUtc = completedAtUtc;
        AccountsChecked = accountsChecked;
        WalletsChecked = walletsChecked;
        InvoicesChecked = invoicesChecked;
        IssueCount = issueCount;
    }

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

        var run = new ReconciliationRun(
            Guid.NewGuid(),
            startedBy,
            startedAtUtc,
            completedAtUtc,
            Math.Max(0, accountsChecked),
            Math.Max(0, walletsChecked),
            Math.Max(0, invoicesChecked),
            issues.Count);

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
