using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Commands.AcknowledgeReconciliationIssue;

public sealed record AcknowledgeReconciliationIssueCommand(
    Guid IssueId,
    Guid ActorId,
    string? Note,
    string RowVersion) : ICommand<ReconciliationIssueDetailResponse>;
