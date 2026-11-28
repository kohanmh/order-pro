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

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;

public sealed record ReversePaymentCommand(
    Guid InvoiceId,
    Guid PaymentId,
    long AmountMinorUnits,
    string Reason,
    string IdempotencyKey) : ICommand<InvoiceOperationResponse>;

internal sealed class ReversePaymentCommandValidator : AbstractValidator<ReversePaymentCommand>
{
    public ReversePaymentCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}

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
