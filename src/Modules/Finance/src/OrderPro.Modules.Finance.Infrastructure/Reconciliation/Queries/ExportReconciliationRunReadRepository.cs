using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Reconciliation;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;
using static OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun.ExportReconciliationRunQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Reconciliation.Queries;

internal sealed class ExportReconciliationRunReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IExportReconciliationRunReadRepository
{
    public Task<int> CountAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM [finance].ReconciliationRuns WHERE Id = @RunId) THEN 1 ELSE 0 END";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "finance.ExportReconciliationRun.Count", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<ExportReconciliationRunQueryHandler.IssueRow>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = """
                SELECT Id, Scope, ResourceId, CachedMinorUnits, LedgerMinorUnits, DifferenceMinorUnits,
                       Status, AssignedTo, AcknowledgedBy, AcknowledgedAtUtc, ResolvedBy, ResolvedAtUtc, ResolutionNote
                FROM [finance].ReconciliationIssues
                WHERE RunId = @RunId
                ORDER BY Scope, ResourceId
                """;
        return executor.QueryAsync<ExportReconciliationRunQueryHandler.IssueRow>(QueryConsistency.Strong, "finance.ExportReconciliationRun.List", sql, parameters, cancellationToken);
    }
}
