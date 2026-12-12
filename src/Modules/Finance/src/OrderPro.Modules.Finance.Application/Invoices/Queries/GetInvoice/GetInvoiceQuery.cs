namespace OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoice;

public sealed record GetInvoiceQuery(Guid Id) : IQuery<InvoiceResponse>;
