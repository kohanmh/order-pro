using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProducts;

internal sealed class ImportProductsCommandValidator : AbstractValidator<ImportProductsCommand>
{
    public const int MaxItems = 5000;

    public ImportProductsCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportProductActions.Upsert
                    or ImportProductActions.Update
                    or ImportProductActions.Archive);
        });
    }
}
