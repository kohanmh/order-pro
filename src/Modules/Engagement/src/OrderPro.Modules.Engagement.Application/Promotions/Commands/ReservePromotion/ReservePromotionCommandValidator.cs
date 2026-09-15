using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.ReservePromotion;

internal sealed class ReservePromotionCommandValidator : AbstractValidator<ReservePromotionCommand>
{
    public ReservePromotionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(80);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
