using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

public sealed record RecordPaymentCommand(
    Guid InvoiceId,
    long AmountMinorUnits,
    string Method,
    string Reference,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;

internal sealed class RecordPaymentCommandValidator : AbstractValidator<RecordPaymentCommand>
{
    public RecordPaymentCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Method).NotEmpty().MaximumLength(64);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class RecordPaymentCommandHandler(
    IInvoiceRepository invoices,
    IPaymentEntryRepository payments,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<RecordPaymentCommand, InvoiceOperationResponse>
{
    public async Task<Result<InvoiceOperationResponse>> Handle(
        RecordPaymentCommand request,
        CancellationToken cancellationToken)
    {
        string key = ResolveKey(request);
        if (string.IsNullOrWhiteSpace(key))
        {
            return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.InvalidIdempotencyKey);
        }

        key = key.Trim();
        return await PaymentMutation.Apply(
            invoices,
            payments,
            clock,
            unitOfWork,
            request.InvoiceId,
            null,
            request.AmountMinorUnits,
            request.Method.Trim(),
            (request.Reference ?? string.Empty).Trim(),
            key,
            PaymentEntryType.Payment,
            cancellationToken);
    }

    private static string ResolveKey(RecordPaymentCommand request)
    {
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return request.IdempotencyKey;
        }

        string reference = request.Reference.Trim();
        if (string.IsNullOrWhiteSpace(reference))
        {
            return string.Empty;
        }

        return $"legacy-payment:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(reference)))}";
    }
}

internal static class PaymentMutation
{
    public static async Task<Result<InvoiceOperationResponse>> Apply(
        IInvoiceRepository invoices,
        IPaymentEntryRepository payments,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid invoiceId,
        Guid? parentPaymentId,
        long amount,
        string method,
        string reference,
        string key,
        PaymentEntryType type,
        CancellationToken cancellationToken)
    {
        PaymentEntry? existing = await payments.GetByIdempotencyKeyAsync(key, cancellationToken);
        Invoice? invoice = await invoices.GetAsync(invoiceId, cancellationToken);

        if (existing is not null)
        {
            if (existing.InvoiceId != invoiceId
                || existing.ParentPaymentId != parentPaymentId
                || existing.Type != type
                || existing.AmountMinorUnits != amount
                || invoice is null)
            {
                return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.IdempotencyConflict);
            }

            Guid? paymentId = type == PaymentEntryType.Payment ? existing.Id : parentPaymentId;
            return InvoiceMappings.Operation(invoice, paymentId, true);
        }

        if (invoice is null)
        {
            return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.NotFound(invoiceId));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow);
        if (type == PaymentEntryType.Payment)
        {
            Result recorded = invoice.RecordPayment(amount, today);
            if (recorded.IsFailure)
            {
                return Result.Failure<InvoiceOperationResponse>(recorded.Error);
            }
        }
        else
        {
            PaymentEntry? payment = parentPaymentId.HasValue
                ? await payments.GetAsync(parentPaymentId.Value, cancellationToken)
                : null;
            if (payment is null || payment.InvoiceId != invoiceId)
            {
                return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.PaymentNotFound);
            }

            long reversed = await payments.GetReversedTotalAsync(payment.Id, cancellationToken);
            if (amount > payment.AmountMinorUnits - reversed)
            {
                return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.ReversalExceedsPayment);
            }

            Result reversedPayment = invoice.ReversePayment(amount, today);
            if (reversedPayment.IsFailure)
            {
                return Result.Failure<InvoiceOperationResponse>(reversedPayment.Error);
            }
        }

        DateTime now = clock.UtcNow;
        Result<PaymentEntry> entry = PaymentEntry.Record(
            invoiceId,
            parentPaymentId,
            type,
            amount,
            method,
            reference,
            key,
            now,
            string.Empty);
        if (entry.IsFailure)
        {
            return Result.Failure<InvoiceOperationResponse>(entry.Error);
        }

        payments.Insert(entry.Value);
        Result save = await unitOfWork.SaveAsync(
            InvoiceErrors.WriteConflict,
            InvoiceErrors.IdempotencyConflict,
            cancellationToken);
        if (save.IsFailure)
        {
            return Result.Failure<InvoiceOperationResponse>(save.Error);
        }

        Guid? createdPaymentId = type == PaymentEntryType.Payment ? entry.Value.Id : parentPaymentId;
        return InvoiceMappings.Operation(invoice, createdPaymentId, false);
    }
}
