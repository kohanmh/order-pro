using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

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
        RuleFor(x => x.QuantityUnit)
            .Must(unit => string.IsNullOrWhiteSpace(unit) || DiscountQuantityUnits.TryParse(unit, out _))
            .MaximumLength(10);
        RuleForEach(x => x.Tiers)
            .Must((command, tier) => DiscountTierInputRules.IsValid(
                command.Category,
                string.IsNullOrWhiteSpace(command.QuantityUnit) ? "Piece" : command.QuantityUnit,
                tier))
            .WithMessage("قالب یا بازه تعداد پله تخفیف نامعتبر است");
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleForEach(x => x.CategoryIds).NotEmpty();
        RuleForEach(x => x.ProductIds).NotEmpty();
        RuleForEach(x => x.ProductRequirements).ChildRules(item =>
        {
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0);
        });
        RuleFor(x => x.ProductRequirements)
            .Must(items => items is null || items.Select(x => x.ProductId).Distinct().Count() == items.Count);
        RuleForEach(x => x.CustomerIds).NotEmpty();
        RuleForEach(x => x.CustomerCategoryIds).NotEmpty();
        RuleForEach(x => x.StoreCategoryIds).NotEmpty();
        RuleForEach(x => x.VendorIds).NotEmpty();
        RuleFor(x => x.ImagePath).MaximumLength(1000);
        RuleFor(x => x)
            .Must(x => !x.ClearImage || string.IsNullOrWhiteSpace(x.ImagePath))
            .WithMessage("Cannot clear and replace the discount image in the same request.");
    }
}
