using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Reconciliation;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;
using static OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns.GetReconciliationRunsQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Reconciliation.Queries;

internal sealed class GetReconciliationRunsReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetReconciliationRunsReadRepository
{
    private const string BaseSql = """
        FROM [finance].[ReconciliationRuns]
        WHERE (
                @Search IS NULL
                OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(36), [StartedBy]) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(20), [AccountsChecked]) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(20), [WalletsChecked]) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(20), [InvoicesChecked]) LIKE N'%' + @Search + N'%'
                OR CONVERT(nvarchar(20), [IssueCount]) LIKE N'%' + @Search + N'%'
              )
        """;

    public Task<int> CountAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"SELECT COUNT(*) {BaseSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "finance.GetReconciliationRuns.Count", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetReconciliationRunsQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
                SELECT
                    [Id] AS {nameof(Row.Id)},
                    [StartedBy] AS {nameof(Row.StartedBy)},
                    [StartedAtUtc] AS {nameof(Row.StartedAtUtc)},
                    [CompletedAtUtc] AS {nameof(Row.CompletedAtUtc)},
                    [AccountsChecked] AS {nameof(Row.AccountsChecked)},
                    [WalletsChecked] AS {nameof(Row.WalletsChecked)},
                    [InvoicesChecked] AS {nameof(Row.InvoicesChecked)},
                    [IssueCount] AS {nameof(Row.IssueCount)}
                {BaseSql}
                ORDER BY [StartedAtUtc] DESC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY
            """;
        return executor.QueryAsync<GetReconciliationRunsQueryHandler.Row>(QueryConsistency.Strong, "finance.GetReconciliationRuns.List", sql, parameters, cancellationToken);
    }
}
