using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.UpdateDiscount;

internal sealed class UpdateDiscountCommandValidator : AbstractValidator<UpdateDiscountCommand>
{
    public UpdateDiscountCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ValueKind).NotEmpty().MaximumLength(20);
        RuleFor(x => x.QuantityUnit).NotEmpty().MaximumLength(10);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.TargetingJson).MaximumLength(32000);
    }
}
