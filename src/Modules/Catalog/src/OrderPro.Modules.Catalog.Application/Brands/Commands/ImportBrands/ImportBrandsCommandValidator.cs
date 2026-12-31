using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Brands.Commands.ImportBrands;

internal sealed class ImportBrandsCommandValidator : AbstractValidator<ImportBrandsCommand>
{
    public const int MaxItems = 5000;

    public ImportBrandsCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportBrandActions.Upsert
                    or ImportBrandActions.Update
                    or ImportBrandActions.Archive);
        });
    }
}
