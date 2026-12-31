using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;

namespace OrderPro.Modules.Finance.Domain.ReconciliationRuns;

public interface IReconciliationRunCommandRepository : IGenericCommandRepository<ReconciliationRun, Guid>
{
    Task<ReconciliationRun?> GetByIssueIdAsync(Guid issueId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(ReconciliationIssue issue, byte[] rowVersion);
}
