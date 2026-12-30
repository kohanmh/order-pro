using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;

public sealed record GetInvoicesQuery(
    Guid? CustomerId,
    string? Status,
    string? Cursor,
    int? Limit,
    string SearchTerm = "",
    DateTime? IssuedFromUtc = null,
    DateTime? IssuedToUtc = null)
    : IQuery<FinancePageResponse<InvoiceResponse>>;
