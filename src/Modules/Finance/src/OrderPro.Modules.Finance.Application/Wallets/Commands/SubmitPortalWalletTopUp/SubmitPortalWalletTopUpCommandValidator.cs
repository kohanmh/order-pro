using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.SubmitPortalWalletTopUp;

internal sealed class SubmitPortalWalletTopUpCommandValidator : AbstractValidator<SubmitPortalWalletTopUpCommand>
{
    public SubmitPortalWalletTopUpCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.AmountMinorUnits).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
