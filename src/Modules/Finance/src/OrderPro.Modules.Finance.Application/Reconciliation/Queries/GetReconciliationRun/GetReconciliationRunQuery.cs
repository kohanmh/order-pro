using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

public sealed record GetReconciliationRunQuery(Guid RunId) : IQuery<ReconciliationRunDetailResponse>;

internal static class ReconciliationRunMappings
{
    internal static ReconciliationIssueDetailResponse Issue(ReconciliationIssue issue) =>
        new(
            issue.Id,
            issue.RunId,
            issue.Scope,
            issue.ResourceId,
            issue.CachedMinorUnits,
            issue.LedgerMinorUnits,
            issue.DifferenceMinorUnits,
            issue.Status.ToString(),
            issue.AssignedTo,
            issue.AcknowledgedBy,
            issue.AcknowledgedAtUtc,
            issue.ResolvedBy,
            issue.ResolvedAtUtc,
            issue.ResolutionNote,
            Convert.ToBase64String(issue.RowVersion));
}
