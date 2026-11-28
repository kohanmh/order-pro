using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReverseInvoicePayments;

public sealed record ReverseInvoicePaymentsCommand(
    Guid InvoiceId,
    string Reason,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;

internal sealed class ReverseInvoicePaymentsCommandValidator : AbstractValidator<ReverseInvoicePaymentsCommand>
{
    public ReverseInvoicePaymentsCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

internal sealed class ReverseInvoicePaymentsCommandHandler(
    IInvoiceRepository invoices,
    IPaymentEntryRepository payments,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReverseInvoicePaymentsCommand, InvoiceOperationResponse>
{
    public async Task<Result<InvoiceOperationResponse>> Handle(
        ReverseInvoicePaymentsCommand request,
        CancellationToken cancellationToken)
    {
        string baseKey = request.IdempotencyKey.Trim();
        string reason = request.Reason.Trim();
        Invoice? invoice = await invoices.GetAsync(request.InvoiceId, cancellationToken);
        if (invoice is null)
        {
            return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.NotFound(request.InvoiceId));
        }

        IReadOnlyList<PaymentEntry> invoicePayments = await payments.GetByInvoiceIdAsync(
            request.InvoiceId,
            cancellationToken);
        int added = 0;
        foreach (PaymentEntry payment in invoicePayments.Where(x => x.Type == PaymentEntryType.Payment))
        {
            string key = PaymentKey(baseKey, payment.Id);
            PaymentEntry? existing = await payments.GetByIdempotencyKeyAsync(key, cancellationToken);
            if (existing is not null)
            {
                if (existing.InvoiceId != request.InvoiceId
                    || existing.ParentPaymentId != payment.Id
                    || existing.Type != PaymentEntryType.Reversal
                    || !string.Equals(existing.Reference, reason, StringComparison.Ordinal))
                {
                    return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.IdempotencyConflict);
                }

                continue;
            }

            long reversed = await payments.GetReversedTotalAsync(payment.Id, cancellationToken);
            long remaining = payment.AmountMinorUnits - reversed;
            if (remaining <= 0)
            {
                continue;
            }

            Result<InvoiceOperationResponse> applied = await PaymentMutation.Apply(
                invoices,
                payments,
                clock,
                unitOfWork,
                request.InvoiceId,
                payment.Id,
                remaining,
                "reversal",
                reason,
                key,
                PaymentEntryType.Reversal,
                cancellationToken);
            if (applied.IsFailure)
            {
                return applied;
            }

            added++;
            invoice = await invoices.GetAsync(request.InvoiceId, cancellationToken)
                ?? invoice;
        }

        return InvoiceMappings.Operation(invoice, null, added == 0);
    }

    private static string PaymentKey(string baseKey, Guid paymentId)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{baseKey}|{paymentId:N}")));
        return $"reverse-all:{hash}";
    }
}
