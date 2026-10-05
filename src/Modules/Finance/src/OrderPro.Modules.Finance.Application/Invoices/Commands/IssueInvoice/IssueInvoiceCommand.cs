using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Abstractions.Idempotency;
using OrderPro.Modules.Finance.Domain.Invoices;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

public sealed record IssueInvoiceLine(Guid ProductId, int Quantity, long UnitPriceMinorUnits);

public sealed record IssueInvoiceCommand(
    Guid CustomerId,
    Guid OrderId,
    string Currency,
    IReadOnlyList<IssueInvoiceLine> Lines,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;

internal sealed class IssueInvoiceCommandValidator : AbstractValidator<IssueInvoiceCommand>
{
    public IssueInvoiceCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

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
            return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.AlreadyExists);
        }

        DateTime now = clock.UtcNow;
        Result<Invoice> created = Invoice.Create(request.CustomerId, request.OrderId, request.Currency, now);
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
                null,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                line.Quantity,
                line.UnitPriceMinorUnits);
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
