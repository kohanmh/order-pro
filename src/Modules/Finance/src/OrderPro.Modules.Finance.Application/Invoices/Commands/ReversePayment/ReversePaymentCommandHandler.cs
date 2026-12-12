using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;

internal sealed class ReversePaymentCommandHandler(
    IInvoiceRepository invoices,
    IPaymentEntryRepository payments,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReversePaymentCommand, InvoiceOperationResponse>
{
    public async Task<Result<InvoiceOperationResponse>> Handle(
        ReversePaymentCommand request,
        CancellationToken cancellationToken)
    {
        string key = ResolveKey(request);
        if (string.IsNullOrWhiteSpace(key))
        {
            return Result.Failure<InvoiceOperationResponse>(InvoiceErrors.InvalidIdempotencyKey);
        }

        return await PaymentMutation.Apply(
            invoices,
            payments,
            clock,
            unitOfWork,
            request.InvoiceId,
            request.PaymentId,
            request.AmountMinorUnits,
            "reversal",
            request.Reason.Trim(),
            key.Trim(),
            PaymentEntryType.Reversal,
            cancellationToken);
    }

    private static string ResolveKey(ReversePaymentCommand request)
    {
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return request.IdempotencyKey;
        }

        return string.Empty;
    }
}
