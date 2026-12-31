using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Promotions.Commands.CreatePromotion;

internal sealed class CreatePromotionCommandValidator : AbstractValidator<CreatePromotionCommand>
{
    public CreatePromotionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(80);
        RuleFor(x => x.ValueKind).NotEmpty().MaximumLength(20);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
