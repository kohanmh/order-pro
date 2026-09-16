using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;

public sealed record GetPaymentsQuery(Guid? InvoiceId, string? Type, string? Cursor, int? Limit)
    : IQuery<FinancePageResponse<PaymentResponse>>;
