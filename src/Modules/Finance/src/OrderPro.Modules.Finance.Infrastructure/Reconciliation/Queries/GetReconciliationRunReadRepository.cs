using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Reconciliation;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;
using static OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun.GetReconciliationRunQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Reconciliation.Queries;

internal sealed class GetReconciliationRunReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetReconciliationRunReadRepository
{
    public Task<GetReconciliationRunQueryHandler.RunRow?> FindAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
                SELECT
                    [Id] AS {nameof(RunRow.Id)},
                    [StartedBy] AS {nameof(RunRow.StartedBy)},
                    [StartedAtUtc] AS {nameof(RunRow.StartedAtUtc)},
                    [CompletedAtUtc] AS {nameof(RunRow.CompletedAtUtc)},
                    [AccountsChecked] AS {nameof(RunRow.AccountsChecked)},
                    [WalletsChecked] AS {nameof(RunRow.WalletsChecked)},
                    [InvoicesChecked] AS {nameof(RunRow.InvoicesChecked)},
                    [IssueCount] AS {nameof(RunRow.IssueCount)}
                FROM [finance].ReconciliationRuns
                WHERE [Id] = @RunId
                """;
        return executor.QuerySingleOrDefaultAsync<GetReconciliationRunQueryHandler.RunRow>(QueryConsistency.Strong, "finance.GetReconciliationRun.Find", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetReconciliationRunQueryHandler.IssueRow>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(IssueRow.Id)},
                [RunId] AS {nameof(IssueRow.RunId)},
                [Scope] AS {nameof(IssueRow.Scope)},
                [ResourceId] AS {nameof(IssueRow.ResourceId)},
                [CachedMinorUnits] AS {nameof(IssueRow.CachedMinorUnits)},
                [LedgerMinorUnits] AS {nameof(IssueRow.LedgerMinorUnits)},
                [DifferenceMinorUnits] AS {nameof(IssueRow.DifferenceMinorUnits)},
                [Status] AS {nameof(IssueRow.Status)},
                [AssignedTo] AS {nameof(IssueRow.AssignedTo)},
                [AcknowledgedBy] AS {nameof(IssueRow.AcknowledgedBy)},
                [AcknowledgedAtUtc] AS {nameof(IssueRow.AcknowledgedAtUtc)},
                [ResolvedBy] AS {nameof(IssueRow.ResolvedBy)},
                [ResolvedAtUtc] AS {nameof(IssueRow.ResolvedAtUtc)},
                [ResolutionNote] AS {nameof(IssueRow.ResolutionNote)},
                [RowVersion] AS {nameof(IssueRow.RowVersion)}
            FROM [finance].[ReconciliationIssues]
            WHERE [RunId] = @RunId
            ORDER BY [Scope], [ResourceId];
            """;
        return executor.QueryAsync<GetReconciliationRunQueryHandler.IssueRow>(QueryConsistency.Strong, "finance.GetReconciliationRun.List", sql, parameters, cancellationToken);
    }
}
