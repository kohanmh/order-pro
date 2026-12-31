using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;

internal sealed class ActivationDiscountCommandValidator : AbstractValidator<ActivationDiscountCommand>
{
    public ActivationDiscountCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
