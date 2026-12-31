using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns;
using OrderPro.Modules.Finance.Domain.ReconciliationRuns.ReconciliationIssues;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.Infrastructure.Finance;

internal sealed class ReconciliationRunRepository(CommandRepositoryContext<FinanceDbContext> session)
    : GenericCommandRepository<ReconciliationRun, Guid, FinanceDbContext>(session), IReconciliationRunCommandRepository
{
    private async Task<ReconciliationRun?> GetWithIssuesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.Issues, cancellationToken);

    public async Task<ReconciliationRun?> GetByIssueIdAsync(Guid issueId, CancellationToken cancellationToken = default)
    {
        ReconciliationIssue? issue = await FirstRelatedAsync<ReconciliationIssue>(x => x.Id == issueId, cancellationToken, tracked: false);

        return issue is null || issue.RunId == Guid.Empty
            ? null
            : await GetWithIssuesAsync(issue.RunId, cancellationToken);
    }

    public void SetOriginalRowVersion(ReconciliationIssue issue, byte[] rowVersion) =>
        SetOriginalValue(issue, x => x.RowVersion, rowVersion);
}
