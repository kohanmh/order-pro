namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

public sealed record ReconciliationIssueDetailResponse(
    Guid Id,
    Guid RunId,
    string Scope,
    Guid ResourceId,
    long CachedMinorUnits,
    long LedgerMinorUnits,
    long DifferenceMinorUnits,
    string Status,
    Guid? AssignedTo,
    Guid? AcknowledgedBy,
    DateTime? AcknowledgedAtUtc,
    Guid? ResolvedBy,
    DateTime? ResolvedAtUtc,
    string ResolutionNote,
    string RowVersion);
public sealed record ReconciliationRunDetailResponse(
    Guid Id,
    Guid StartedBy,
    DateTime StartedAtUtc,
    DateTime CompletedAtUtc,
    int AccountsChecked,
    int WalletsChecked,
    int InvoicesChecked,
    int IssueCount,
    IReadOnlyList<ReconciliationIssueDetailResponse> Issues);