using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

internal sealed class GetWalletLedgerQueryHandler(IGetWalletLedgerReadRepository repository)
    : IQueryHandler<GetWalletLedgerQuery, PaginatedResult<WalletLedgerResponse>>
{
    public async Task<Result<PaginatedResult<WalletLedgerResponse>>> Handle(
        GetWalletLedgerQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        var filter = new { request.CustomerId, Search = search };

        int totalCount = await repository.CountAsync(filter, cancellationToken);

        var parameters = new
        {
            filter.CustomerId,
            filter.Search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        var rows = (await repository.ListAsync(parameters, cancellationToken)).ToList();

        return new PaginatedResult<WalletLedgerResponse>(rows, page, pageSize, totalCount);
    }
}

internal interface IGetWalletLedgerReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<int> CountAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<WalletLedgerResponse>> ListAsync(object parameters, CancellationToken cancellationToken);
}
