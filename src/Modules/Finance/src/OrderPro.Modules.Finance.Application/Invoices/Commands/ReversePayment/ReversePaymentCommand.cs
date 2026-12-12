namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;

public sealed record ReversePaymentCommand(
    Guid InvoiceId,
    Guid PaymentId,
    long AmountMinorUnits,
    string Reason,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;
