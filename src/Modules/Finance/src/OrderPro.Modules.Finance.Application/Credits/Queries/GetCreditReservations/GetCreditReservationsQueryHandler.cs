using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;

internal sealed class GetCreditReservationsQueryHandler(ICreditHistoryQueryRepository history)
    : IQueryHandler<GetCreditReservationsQuery, FinancePageResponse<CreditReservationResponse>>
{
    public async Task<Result<FinancePageResponse<CreditReservationResponse>>> Handle(
        GetCreditReservationsQuery request,
        CancellationToken cancellationToken)
    {
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();
        var rows = (await history.ReservationsAsync(request.AccountId, status, search, after, limit + 1, cancellationToken)).ToList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
