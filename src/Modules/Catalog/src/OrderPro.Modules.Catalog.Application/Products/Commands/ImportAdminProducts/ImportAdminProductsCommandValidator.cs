using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportAdminProducts;

internal sealed class ImportAdminProductsCommandValidator : AbstractValidator<ImportAdminProductsCommand>
{
    public ImportAdminProductsCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Csv).NotEmpty();
    }
}
