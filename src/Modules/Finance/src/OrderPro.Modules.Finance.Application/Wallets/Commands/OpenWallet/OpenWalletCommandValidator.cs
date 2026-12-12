namespace OrderPro.Modules.Finance.Application.Wallets.Commands.OpenWallet;

internal sealed class OpenWalletCommandValidator : AbstractValidator<OpenWalletCommand>
{
    public OpenWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.OpeningBalanceMinorUnits).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
