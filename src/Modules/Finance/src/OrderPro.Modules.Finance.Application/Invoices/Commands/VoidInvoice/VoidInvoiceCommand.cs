namespace OrderPro.Modules.Finance.Application.Invoices.Commands.VoidInvoice;

public sealed record VoidInvoiceCommand(
    Guid InvoiceId,
    Guid ActorId,
    string Reason,
    string RowVersion,
    string IdempotencyKey) : ICommand<InvoiceResponse>;
