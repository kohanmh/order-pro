using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitWalletTopUp;

internal sealed class SubmitWalletTopUpCommandValidator : AbstractValidator<SubmitWalletTopUpCommand>
{
    public SubmitWalletTopUpCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Note).MaximumLength(2000);
        RuleFor(x => x.ReferenceNumber).MaximumLength(100);
    }
}
