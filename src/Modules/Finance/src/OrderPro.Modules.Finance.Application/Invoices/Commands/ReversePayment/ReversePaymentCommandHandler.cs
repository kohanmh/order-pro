using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Domain.Invoices.PaymentEntries;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;

internal sealed class ReversePaymentCommandHandler(
    IInvoiceCommandRepository invoices,
    IPaymentEntryCommandRepository payments,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReversePaymentCommand, InvoiceOperationResponse>
{
    public async Task<Result<InvoiceOperationResponse>> Handle(
        ReversePaymentCommand request,
        CancellationToken cancellationToken)
    {
        if (!IdempotencyKey.TryCreate(request.IdempotencyKey, out IdempotencyKey? key))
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
            key.Value,
            PaymentEntryType.Reversal,
            cancellationToken);
    }

}
