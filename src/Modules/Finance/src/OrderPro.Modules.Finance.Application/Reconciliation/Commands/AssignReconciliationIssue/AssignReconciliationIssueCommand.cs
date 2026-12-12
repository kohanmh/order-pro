using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.AssignReconciliationIssue;

public sealed record AssignReconciliationIssueCommand(
    Guid IssueId,
    Guid AssigneeId,
    string RowVersion) : ICommand<ReconciliationIssueDetailResponse>;
