using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

internal sealed class IssueInvoiceCommandHandler(
    IInvoiceRepository invoices,
    IPaymentEntryRepository payments,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<IssueInvoiceCommand, InvoiceOperationResponse>
{
    public async Task<Result<InvoiceOperationResponse>> Handle(
        IssueInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        string key = request.IdempotencyKey.Trim();
        string fingerprint = ComputeFingerprint(request);
        PaymentEntry? existing = await payments.GetByIdempotencyKeyAsync(key, cancellationToken);

        if (existing is not null)
        {
            if (existing.Type != PaymentEntryType.InvoiceIssued
                || !string.Equals(existing.Method, "invoice-issued", StringComparison.Ordinal)
                || !string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.IdempotencyConflict);
            }

            Invoice? prior = await invoices.GetAsync(existing.InvoiceId, cancellationToken);
            return prior is null
                ? Result.Failure<InvoiceOperationResponse>(InvoiceErrors.IdempotencyConflict)
                : InvoiceMappings.Operation(prior, null, true);
        }

        Invoice? orderInvoice = await invoices.GetByOrderIdAsync(request.OrderId, cancellationToken);
        if (orderInvoice is not null)
        {
            return InvoiceMappings.Operation(orderInvoice, null, true);
        }

        DateTime now = clock.UtcNow;
        Result<Invoice> created = Invoice.Create(
            request.CustomerId,
            request.OrderId,
            request.Currency,
            now,
            InvoiceHeaderSnapshots.Create(
                request.CustomerNameSnapshot,
                request.StoreNameSnapshot,
                request.VendorNameSnapshot,
                request.CustomerNationalCodeSnapshot,
                request.CustomerEconomicCodeSnapshot,
                request.CustomerAddressSnapshot,
                request.CustomerPostalCodeSnapshot,
                request.StoreAddressSnapshot),
            request.DueDate ?? DateOnly.FromDateTime(now.AddDays(30)));
        if (created.IsFailure)
        {
            return Result.Failure<InvoiceOperationResponse>(created.Error);
        }

        Invoice invoice = created.Value;
        foreach (IssueInvoiceLine line in request.Lines)
        {
            Result<InvoiceLine> invoiceLine = InvoiceLine.Create(
                invoice.Id,
                line.ProductId,
                line.SourceOrderItemId,
                line.ProductNameSnapshot ?? string.Empty,
                line.ProductSkuSnapshot ?? string.Empty,
                line.UnitSnapshot ?? string.Empty,
                line.VendorNameSnapshot ?? string.Empty,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.UnitCostMinorUnits,
                line.DiscountMinorUnits,
                line.TaxPercent,
                line.TaxMinorUnits,
                line.PricingSource ?? string.Empty,
                line.PricingReference ?? string.Empty);
            if (invoiceLine.IsFailure)
            {
                return Result.Failure<InvoiceOperationResponse>(invoiceLine.Error);
            }

            Result added = invoice.AddLine(invoiceLine.Value);
            if (added.IsFailure)
            {
                return Result.Failure<InvoiceOperationResponse>(added.Error);
            }

            invoices.InsertLine(invoiceLine.Value);
        }

        Result<PaymentEntry> issued = PaymentEntry.Record(
            invoice.Id,
            null,
            PaymentEntryType.InvoiceIssued,
            invoice.TotalMinorUnits,
            "invoice-issued",
            request.OrderId.ToString("D"),
            key,
            now,
            fingerprint);
        if (issued.IsFailure)
        {
            return Result.Failure<InvoiceOperationResponse>(issued.Error);
        }

        invoice.RecordIssued();
        invoices.Insert(invoice);
        payments.Insert(issued.Value);
        Result save = await unitOfWork.SaveAsync(
            InvoiceErrors.WriteConflict,
            InvoiceErrors.IdempotencyConflict,
            cancellationToken);
        return save.IsFailure
            ? Result.Failure<InvoiceOperationResponse>(save.Error)
            : InvoiceMappings.Operation(invoice, null, false);
    }

    private static string ComputeFingerprint(IssueInvoiceCommand request)
    {
        string currency = request.Currency.Trim().ToUpperInvariant();
        IEnumerable<string> lines = request.Lines
            .Select(x => $"{x.ProductId:N}:{x.Quantity}:{x.UnitPriceMinorUnits}")
            .OrderBy(x => x, StringComparer.Ordinal);
        string canonical = $"{request.CustomerId:N}|{request.OrderId:N}|{currency}|{string.Join(';', lines)}";
        return FinanceFingerprint.ComputeLower(canonical);
    }
}
