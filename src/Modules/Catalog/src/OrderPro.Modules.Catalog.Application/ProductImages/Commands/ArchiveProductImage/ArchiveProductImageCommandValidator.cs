using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Commands.ArchiveProductImage;

internal sealed class ArchiveProductImageCommandValidator : AbstractValidator<ArchiveProductImageCommand>
{
    public ArchiveProductImageCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
