using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ImportVendorProducts;

internal sealed class ImportVendorProductsCommandValidator : AbstractValidator<ImportVendorProductsCommand>
{
    public const int MaxItems = 5000;

    public ImportVendorProductsCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
            item.RuleFor(x => x.VendorBranchId).NotEmpty();
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportVendorProductActions.Upsert
                    or ImportVendorProductActions.Update
                    or ImportVendorProductActions.Archive);
        });
    }
}
