using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditLedger;

internal sealed class GetCreditLedgerQueryHandler(ICreditHistoryQueryRepository history)
    : IQueryHandler<GetCreditLedgerQuery, FinancePageResponse<CreditLedgerResponse>>
{
    public async Task<Result<FinancePageResponse<CreditLedgerResponse>>> Handle(
        GetCreditLedgerQuery request,
        CancellationToken cancellationToken)
    {
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        var rows = (await history.LedgerAsync(request.CustomerId, search, after, limit + 1, cancellationToken)).ToList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
