namespace OrderPro.Modules.Finance.Application.Invoices.Commands.RecordInvoiceIssuanceFailure;

internal sealed class RecordInvoiceIssuanceFailureCommandValidator
    : AbstractValidator<RecordInvoiceIssuanceFailureCommand>
{
    public RecordInvoiceIssuanceFailureCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
