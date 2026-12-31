using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;

internal sealed class GetPaymentsQueryHandler(IPaymentQueryRepository payments)
    : IQueryHandler<GetPaymentsQuery, FinancePageResponse<PaymentResponse>>
{
    public async Task<Result<FinancePageResponse<PaymentResponse>>> Handle(
        GetPaymentsQuery request,
        CancellationToken cancellationToken)
    {
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        string? type = string.IsNullOrWhiteSpace(request.Type) ? null : request.Type.Trim();
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        var rows = (await payments.ListAsync(request.InvoiceId, type, search, after, limit + 1, cancellationToken)).ToList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
