using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.WithdrawWallet;

internal sealed class WithdrawWalletCommandValidator : AbstractValidator<WithdrawWalletCommand>
{
    public WithdrawWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
