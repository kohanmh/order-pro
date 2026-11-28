using OrderPro.Modules.Catalog.Domain.Products;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.UploadBrandImage;

internal sealed class UploadBrandImageCommandValidator : AbstractValidator<UploadBrandImageCommand>
{
    public UploadBrandImageCommandValidator()
    {
        RuleFor(command => command.Content)
            .NotNull()
            .Must(content => content.Length > 0 && content.Length <= CatalogImagePolicy.MaxBytes);
        RuleFor(command => command.FileName).NotEmpty().MaximumLength(260);
    }
}
