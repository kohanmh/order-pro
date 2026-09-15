using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.TransitionPromotion;

internal sealed class TransitionPromotionCommandValidator : AbstractValidator<TransitionPromotionCommand>
{
    public TransitionPromotionCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
