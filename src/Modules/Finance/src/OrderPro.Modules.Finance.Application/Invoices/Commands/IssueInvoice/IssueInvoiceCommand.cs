using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

public sealed record IssueInvoiceCommand(
    Guid CustomerId,
    Guid OrderId,
    string Currency,
    IReadOnlyList<IssueInvoiceLine> Lines,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;
