using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices;

public sealed record InvoiceOperationResponse(
    Guid InvoiceId,
    Guid? PaymentId,
    string Status,
    long TotalMinorUnits,
    long PaidMinorUnits,
    long BalanceMinorUnits,
    bool Replayed);

public sealed record InvoiceResponse(
    Guid Id,
    string InvoiceNumber,
    Guid CustomerId,
    Guid OrderId,
    string Currency,
    long TotalMinorUnits,
    long PaidMinorUnits,
    string Status,
    DateTime IssuedAtUtc);

public sealed record PaymentResponse(
    Guid Id,
    Guid InvoiceId,
    Guid? ParentPaymentId,
    string Type,
    long AmountMinorUnits,
    string Method,
    string Reference,
    DateTime OccurredAtUtc);

internal static class InvoiceMappings
{
    public static InvoiceOperationResponse Operation(Invoice invoice, Guid? paymentId, bool replayed) =>
        new(
            invoice.Id,
            paymentId,
            InvoicePaymentStatusPolicy.WireName(invoice.Status),
            invoice.TotalMinorUnits,
            invoice.PaidMinorUnits,
            invoice.OutstandingMinorUnits,
            replayed);

    public static InvoiceResponse Invoice(Invoice invoice) =>
        new(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.CustomerId,
            invoice.OrderId,
            invoice.Currency,
            invoice.TotalMinorUnits,
            invoice.PaidMinorUnits,
            InvoicePaymentStatusPolicy.WireName(invoice.Status),
            invoice.IssuedAtUtc);

    public static PaymentResponse Payment(PaymentEntry entry) =>
        new(
            entry.Id,
            entry.InvoiceId,
            entry.ParentPaymentId,
            entry.Type.ToString(),
            entry.AmountMinorUnits,
            entry.Method,
            entry.Reference,
            entry.OccurredAtUtc);
}
