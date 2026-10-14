using FluentValidation;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Upload.Commands.UploadFile;

internal sealed class UploadFileCommandValidator : AbstractValidator<UploadFileCommand>
{
    public UploadFileCommandValidator()
    {
        RuleFor(command => command.Content)
            .NotNull()
            .Must(content => content.Length > 0 && content.Length <= CatalogImagePolicy.MaxBytes);
        RuleFor(command => command.FileName).NotEmpty().MaximumLength(260);
        RuleFor(command => command.Group).NotEmpty().MaximumLength(32);
    }
}
