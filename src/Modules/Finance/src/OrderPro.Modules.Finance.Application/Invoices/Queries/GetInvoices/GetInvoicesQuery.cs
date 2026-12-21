using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;

public sealed record GetInvoicesQuery(
    Guid? CustomerId,
    string? Status,
    string? Cursor,
    int? Limit,
    string SearchTerm = "")
    : IQuery<FinancePageResponse<InvoiceResponse>>;
