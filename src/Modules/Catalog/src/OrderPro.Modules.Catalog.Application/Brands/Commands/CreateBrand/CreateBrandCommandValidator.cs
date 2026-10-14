using FluentValidation;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

internal sealed class CreateBrandCommandValidator : AbstractValidator<CreateBrandCommand>
{
    public CreateBrandCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(350);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.LatinName).MaximumLength(300);
        RuleFor(x => x.ImageFileName).MaximumLength(260);
        RuleFor(x => x.ImageContent)
            .Must(content => content is null || content.Length > 0 && content.Length <= CatalogImagePolicy.MaxBytes);
    }
}
