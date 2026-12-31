using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProductCategories;

internal sealed class ImportProductCategoriesCommandValidator : AbstractValidator<ImportProductCategoriesCommand>
{
    public const int MaxItems = 5000;

    public ImportProductCategoriesCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.CategoryId).NotEmpty();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportProductCategoryActions.Upsert
                    or ImportProductCategoryActions.Update
                    or ImportProductCategoryActions.Archive);
        });
    }
}
