using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ArchivePromotion;

internal sealed class ArchivePromotionCommandValidator : AbstractValidator<ArchivePromotionCommand>
{
    public ArchivePromotionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
