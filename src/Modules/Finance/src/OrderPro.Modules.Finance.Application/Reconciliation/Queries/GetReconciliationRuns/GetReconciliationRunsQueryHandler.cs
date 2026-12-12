using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;

internal sealed class GetReconciliationRunsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReconciliationRunsQuery, PaginatedResult<ReconciliationRunResponse>>
{
    public async Task<Result<PaginatedResult<ReconciliationRunResponse>>> Handle(
        GetReconciliationRunsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT COUNT(*) FROM [finance].ReconciliationRuns",
                cancellationToken: cancellationToken));
        string reconciliationSql =
            $"""
                SELECT 
                    [Id] AS {nameof(Row.Id)},
                    [StartedBy] AS {nameof(Row.StartedBy)},
                    [StartedAtUtc] AS {nameof(Row.StartedAtUtc)},
                    [CompletedAtUtc] AS {nameof(Row.CompletedAtUtc)},
                    [AccountsChecked] AS {nameof(Row.AccountsChecked)},
                    [WalletsChecked] AS {nameof(Row.WalletsChecked)},
                    [InvoicesChecked] AS {nameof(Row.InvoicesChecked)},
                    [IssueCount] AS {nameof(Row.IssueCount)}
                FROM [finance].[ReconciliationRuns]
                ORDER BY [StartedAtUtc] DESC
                OFFSET @Offset ROWS 
                FETCH NEXT @PageSize ROWS ONLY
            """;
        List<Row> rows = (await connection.QueryAsync<Row>(
            new CommandDefinition(
                reconciliationSql,
                new { Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<ReconciliationRunResponse>(
            rows.Select(x => new ReconciliationRunResponse(
                x.Id,
                x.StartedBy,
                x.StartedAtUtc,
                x.CompletedAtUtc,
                x.AccountsChecked,
                x.WalletsChecked,
                x.InvoicesChecked,
                x.IssueCount)).ToList(),
            page,
            pageSize,
            totalCount);
    }

    private sealed record Row(
        Guid Id,
        Guid StartedBy,
        DateTime StartedAtUtc,
        DateTime CompletedAtUtc,
        int AccountsChecked,
        int WalletsChecked,
        int InvoicesChecked,
        int IssueCount);
}
