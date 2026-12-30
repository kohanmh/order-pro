using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStores;

internal sealed class ImportStoresCommandValidator : AbstractValidator<ImportStoresCommand>
{
    public const int MaxItems = 5000;

    public ImportStoresCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.CustomerId).NotEmpty();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportStoreActions.Upsert
                    or ImportStoreActions.Update
                    or ImportStoreActions.Archive);
        });
    }
}
