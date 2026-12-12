namespace OrderPro.Modules.Finance.Application.Wallets.Commands.ReviewWalletTopUp;

internal sealed class ReviewWalletTopUpCommandValidator : AbstractValidator<ReviewWalletTopUpCommand>
{
    public ReviewWalletTopUpCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.TopUpId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.ReviewNote).MaximumLength(2000);
    }
}
