using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;

internal sealed class BulkArchiveProductsCommandValidator : AbstractValidator<BulkArchiveProductsCommand>
{
    public BulkArchiveProductsCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.RowVersion).NotEmpty();
        });
    }
}
