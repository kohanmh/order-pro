namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

public sealed record RecordPaymentCommand(
    Guid InvoiceId,
    long AmountMinorUnits,
    string Method,
    string Reference,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;
