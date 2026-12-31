using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Categories.Commands.ImportCategories;

internal sealed class ImportCategoriesCommandValidator : AbstractValidator<ImportCategoriesCommand>
{
    public const int MaxItems = 5000;

    public ImportCategoriesCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportCategoryActions.Upsert
                    or ImportCategoryActions.Update
                    or ImportCategoryActions.Archive);
        });
    }
}
