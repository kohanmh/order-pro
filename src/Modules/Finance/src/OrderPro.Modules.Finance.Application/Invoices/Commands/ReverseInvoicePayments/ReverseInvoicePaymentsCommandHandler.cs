using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using System.Security.Cryptography;
using System.Text;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReverseInvoicePayments;

internal sealed class ReverseInvoicePaymentsCommandHandler(
    IInvoiceCommandRepository invoices,
    IPaymentEntryCommandRepository payments,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReverseInvoicePaymentsCommand, InvoiceOperationResponse>
{
    public async Task<Result<InvoiceOperationResponse>> Handle(
        ReverseInvoicePaymentsCommand request,
        CancellationToken cancellationToken)
    {
        string baseKey = IdempotencyKey.Create(request.IdempotencyKey).Value;
        string reason = request.Reason.Trim();
        Invoice? invoice = await invoices.GetByIdAsync(request.InvoiceId, cancellationToken);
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
            invoice = await invoices.GetByIdAsync(request.InvoiceId, cancellationToken)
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
