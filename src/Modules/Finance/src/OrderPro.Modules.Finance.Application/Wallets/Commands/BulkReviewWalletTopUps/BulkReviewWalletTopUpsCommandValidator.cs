using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Finance.Application.Wallets.Commands.BulkReviewWalletTopUps;

internal sealed class BulkReviewWalletTopUpsCommandValidator : AbstractValidator<BulkReviewWalletTopUpsCommand>
{
    public BulkReviewWalletTopUpsCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.ReviewNote).MaximumLength(2000);
        RuleFor(x => x.Lines).NotEmpty().Must(x => x.Count <= 100);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.TopUpId).NotEmpty();
            line.RuleFor(x => x.RowVersion).NotEmpty();
        });
    }
}
