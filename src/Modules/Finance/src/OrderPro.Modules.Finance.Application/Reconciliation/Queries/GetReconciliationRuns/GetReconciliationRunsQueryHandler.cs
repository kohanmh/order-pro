using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;

namespace OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;

internal sealed class GetReconciliationRunsQueryHandler(IGetReconciliationRunsReadRepository repository)
    : IQueryHandler<GetReconciliationRunsQuery, PaginatedResult<ReconciliationRunResponse>>
{
    public async Task<Result<PaginatedResult<ReconciliationRunResponse>>> Handle(
        GetReconciliationRunsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        int totalCount = await repository.CountAsync(new { Search = search }, cancellationToken);
        var rows = (await repository.ListAsync(new { Search = search, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken)).ToList();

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

    internal sealed record Row(
        Guid Id,
        Guid StartedBy,
        DateTime StartedAtUtc,
        DateTime CompletedAtUtc,
        int AccountsChecked,
        int WalletsChecked,
        int InvoicesChecked,
        int IssueCount);
}

internal interface IGetReconciliationRunsReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<int> CountAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetReconciliationRunsQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken);
}
