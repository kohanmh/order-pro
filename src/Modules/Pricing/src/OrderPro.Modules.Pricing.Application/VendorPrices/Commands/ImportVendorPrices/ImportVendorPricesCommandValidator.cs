using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ImportVendorPrices;

internal sealed class ImportVendorPricesCommandValidator : AbstractValidator<ImportVendorPricesCommand>
{
    public const int MaxItems = 5000;

    public ImportVendorPricesCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.VendorProductId).NotEmpty();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportVendorPriceActions.Upsert
                    or ImportVendorPriceActions.Update
                    or ImportVendorPriceActions.Archive);
        });
    }
}
