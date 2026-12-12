using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.ResolveReconciliationIssue;

public sealed record ResolveReconciliationIssueCommand(
    Guid IssueId,
    Guid ActorId,
    string Note,
    string RowVersion) : ICommand<ReconciliationIssueDetailResponse>;
