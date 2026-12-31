using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.DepositWallet;

internal sealed class DepositWalletCommandValidator : AbstractValidator<DepositWalletCommand>
{
    public DepositWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
