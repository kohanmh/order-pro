using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
namespace OrderPro.Modules.Finance.Domain.ReconciliationRuns;

public interface IReconciliationRunRepository
{
    Task<ReconciliationRun?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ReconciliationRun?> GetByIssueIdAsync(Guid issueId, CancellationToken cancellationToken = default);

    void Insert(ReconciliationRun run);

    void SetOriginalRowVersion(ReconciliationIssue issue, byte[] rowVersion);
}
