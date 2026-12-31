using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccounts;

internal sealed class GetCreditAccountsQueryHandler(
    IGetCreditAccountsReadRepository repository,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetCreditAccountsQuery, FinancePageResponse<CreditAccountResponse>>
{
    public async Task<Result<FinancePageResponse<CreditAccountResponse>>> Handle(
        GetCreditAccountsQuery request,
        CancellationToken cancellationToken)
    {
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        var rows = (await repository.ListAsync(new
                {
                    Take = limit + 1,
                    After = after,
                    request.CustomerId,
                    Search = search,
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                }, cancellationToken)).ToList();

        return FinancePage.Create(rows.Select(Map).ToList(), limit, x => x.Id);
    }

    private static CreditAccountResponse Map(Row row) =>
        new(
            row.Id,
            row.CustomerId,
            row.LimitMinorUnits,
            row.CommittedMinorUnits,
            row.ReservedMinorUnits,
            row.LimitMinorUnits - row.CommittedMinorUnits - row.ReservedMinorUnits);

    internal sealed record Row(
        Guid Id,
        Guid CustomerId,
        long LimitMinorUnits,
        long CommittedMinorUnits,
        long ReservedMinorUnits);
}

internal interface IGetCreditAccountsReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<IReadOnlyList<GetCreditAccountsQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken);
}
