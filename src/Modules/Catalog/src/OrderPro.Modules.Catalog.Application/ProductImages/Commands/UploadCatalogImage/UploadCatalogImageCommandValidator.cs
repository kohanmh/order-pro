using FluentValidation;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.UploadCatalogImage;

internal sealed class UploadCatalogImageCommandValidator : AbstractValidator<UploadCatalogImageCommand>
{
    public UploadCatalogImageCommandValidator()
    {
        RuleFor(x => x.Content)
            .NotNull()
            .Must(content => content.Length > 0 && content.Length <= CatalogImagePolicy.MaxBytes);
    }
}
