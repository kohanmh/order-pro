namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReverseInvoicePayments;

public sealed record ReverseInvoicePaymentsCommand(
    Guid InvoiceId,
    string Reason,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;
