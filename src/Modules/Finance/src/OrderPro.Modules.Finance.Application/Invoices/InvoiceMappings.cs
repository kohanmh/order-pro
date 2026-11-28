using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Invoices;

public sealed record InvoiceOperationResponse(
    Guid InvoiceId,
    Guid? PaymentId,
    string Status,
    long TotalMinorUnits,
    long PaidMinorUnits,
    long BalanceMinorUnits,
    bool Replayed);

public sealed record InvoiceLineResponse(
    Guid Id,
    Guid ProductId,
    Guid? SourceOrderItemId,
    int Quantity,
    long UnitPriceMinorUnits,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    long NetMinorUnits,
    string ProductNameSnapshot,
    string ProductSkuSnapshot,
    string UnitSnapshot,
    string VendorNameSnapshot);

public sealed record InvoiceResponse(
    Guid Id,
    string InvoiceNumber,
    Guid CustomerId,
    Guid OrderId,
    string Currency,
    long TotalMinorUnits,
    long PaidMinorUnits,
    long CreditedMinorUnits,
    string Status,
    string DocumentStatus,
    DateTime IssuedAtUtc,
    DateOnly? DueDate,
    string CustomerNameSnapshot,
    string StoreNameSnapshot,
    string VendorNameSnapshot,
    string CustomerNationalCodeSnapshot,
    string CustomerEconomicCodeSnapshot,
    string CustomerAddressSnapshot,
    string CustomerPostalCodeSnapshot,
    string StoreAddressSnapshot,
    Guid? VoidedBy,
    DateTime? VoidedAtUtc,
    string VoidReason,
    string RowVersion,
    IReadOnlyList<InvoiceLineResponse> Lines,
    IReadOnlyList<PaymentResponse> Payments);

public sealed record PaymentResponse(
    Guid Id,
    Guid InvoiceId,
    Guid? ParentPaymentId,
    string Type,
    long AmountMinorUnits,
    string Method,
    string Reference,
    DateTime OccurredAtUtc,
    string InvoiceNumber = "");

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

    public static InvoiceResponse Invoice(
        Invoice invoice,
        IReadOnlyList<PaymentResponse>? payments = null,
        DateOnly? statusAsOf = null)
    {
        string status = InvoicePaymentStatusPolicy.WireName(invoice.Status);
        if (statusAsOf.HasValue)
        {
            Result<InvoiceStatus> recomputed = InvoicePaymentStatusPolicy.Compute(
                invoice.TotalMinorUnits,
                invoice.PaidMinorUnits,
                invoice.ReversedMinorUnits,
                invoice.DueDate,
                statusAsOf.Value);
            if (recomputed.IsSuccess)
            {
                status = InvoicePaymentStatusPolicy.WireName(recomputed.Value);
            }
        }

        return new(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.CustomerId,
            invoice.OrderId,
            invoice.Currency,
            invoice.TotalMinorUnits,
            invoice.PaidMinorUnits,
            invoice.CreditedMinorUnits,
            status,
            invoice.DocumentStatus.ToString(),
            invoice.IssuedAtUtc,
            invoice.DueDate,
            invoice.CustomerNameSnapshot,
            invoice.StoreNameSnapshot,
            invoice.VendorNameSnapshot,
            invoice.CustomerNationalCodeSnapshot,
            invoice.CustomerEconomicCodeSnapshot,
            invoice.CustomerAddressSnapshot,
            invoice.CustomerPostalCodeSnapshot,
            invoice.StoreAddressSnapshot,
            invoice.VoidedBy,
            invoice.VoidedAtUtc,
            invoice.VoidReason,
            Convert.ToBase64String(invoice.RowVersion),
            [.. invoice.Lines.Select(Line)],
            payments ?? []);
    }

    public static InvoiceLineResponse Line(InvoiceLine line) =>
        new(
            line.Id,
            line.ProductId,
            line.SourceOrderItemId,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.DiscountMinorUnits,
            line.TaxPercent,
            line.TaxMinorUnits,
            line.NetMinorUnits,
            line.ProductNameSnapshot,
            line.ProductSkuSnapshot,
            line.UnitSnapshot,
            line.VendorNameSnapshot);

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
