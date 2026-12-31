using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportAdminProducts;

internal sealed class ImportAdminProductsCommandValidator : AbstractValidator<ImportAdminProductsCommand>
{
    public ImportAdminProductsCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Csv).NotEmpty();
    }
}
