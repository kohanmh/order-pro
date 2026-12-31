using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordPayment;

internal sealed class RecordPaymentCommandValidator : AbstractValidator<RecordPaymentCommand>
{
    public RecordPaymentCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Method).NotEmpty().MaximumLength(64);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
