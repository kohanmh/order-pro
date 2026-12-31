using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Invoices.Commands.ReverseInvoicePayments;

internal sealed class ReverseInvoicePaymentsCommandValidator : AbstractValidator<ReverseInvoicePaymentsCommand>
{
    public ReverseInvoicePaymentsCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
