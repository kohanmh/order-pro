namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

public sealed record ReconciliationRunResponse(
    Guid Id,
    Guid StartedBy,
    DateTime StartedAtUtc,
    DateTime CompletedAtUtc,
    int AccountsChecked,
    int WalletsChecked,
    int InvoicesChecked,
    int IssueCount);
