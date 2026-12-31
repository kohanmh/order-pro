using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

internal sealed class GetWalletsQueryHandler(
    IGetWalletsReadRepository repository,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetWalletsQuery, PaginatedResult<WalletAdminResponse>>
{
    public async Task<Result<PaginatedResult<WalletAdminResponse>>> Handle(
        GetWalletsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid? customerId = request.CustomerId is Guid id && id != Guid.Empty ? id : null;

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(matchedId => matchedId != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        var filter = new
        {
            CustomerId = customerId,
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
        };

        int totalCount = await repository.CountAsync(filter, cancellationToken);

        var parameters = new
        {
            filter.CustomerId,
            filter.Search,
            filter.HasCustomerMatch,
            filter.CustomerIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        var rows = (await repository.ListAsync(parameters, cancellationToken)).ToList();

        if (rows.Count == 0)
        {
            return new PaginatedResult<WalletAdminResponse>([], page, pageSize, totalCount);
        }

        Guid[] customerIds = [.. rows.Select(r => r.CustomerId).Distinct()];
        IReadOnlyDictionary<Guid, string> names = await customers.GetCustomerNamesAsync(
            customerIds,
            cancellationToken);

        var items = rows
            .Select(r => new WalletAdminResponse(
                r.Id,
                r.CustomerId,
                r.BalanceMinorUnits,
                r.IsActive,
                new WalletCustomerResponse(r.CustomerId, names.GetValueOrDefault(r.CustomerId) ?? string.Empty)))
            .ToList();

        return new PaginatedResult<WalletAdminResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record WalletRow(Guid Id, Guid CustomerId, long BalanceMinorUnits, bool IsActive);
}

internal interface IGetWalletsReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<int> CountAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetWalletsQueryHandler.WalletRow>> ListAsync(object parameters, CancellationToken cancellationToken);
}
