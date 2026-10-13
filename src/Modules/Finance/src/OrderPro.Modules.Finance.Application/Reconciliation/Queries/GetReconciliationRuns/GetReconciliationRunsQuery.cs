using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;

public sealed record GetReconciliationRunsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<ReconciliationRunResponse>>;

internal sealed class GetReconciliationRunsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReconciliationRunsQuery, PaginatedResult<ReconciliationRunResponse>>
{
    public async Task<Result<PaginatedResult<ReconciliationRunResponse>>> Handle(
        GetReconciliationRunsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT COUNT(*) FROM [finance].ReconciliationRuns",
                cancellationToken: cancellationToken));

        List<Row> rows = (await connection.QueryAsync<Row>(
            new CommandDefinition(
                """
                SELECT Id, StartedBy, StartedAtUtc, CompletedAtUtc,
                       AccountsChecked, WalletsChecked, InvoicesChecked, IssueCount
                FROM [finance].ReconciliationRuns
                ORDER BY StartedAtUtc DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
                """,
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
