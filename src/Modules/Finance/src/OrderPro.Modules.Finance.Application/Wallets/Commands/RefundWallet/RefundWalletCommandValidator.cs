using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.RefundWallet;

internal sealed class RefundWalletCommandValidator : AbstractValidator<RefundWalletCommand>
{
    public RefundWalletCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
