using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

internal sealed class CreateBrandCommandValidator : AbstractValidator<CreateBrandCommand>
{
    public CreateBrandCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(350);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.LatinName).MaximumLength(300);
        RuleFor(x => x.ImagePath).MaximumLength(1000);
    }
}
