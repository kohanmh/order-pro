using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;

internal sealed class ImportStoreVendorBranchesCommandValidator
    : AbstractValidator<ImportStoreVendorBranchesCommand>
{
    public const int MaxItems = 5000;

    public ImportStoreVendorBranchesCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(IdempotencyKey.MaxLength);
            item.RuleFor(x => x.StoreId).NotEmpty();
            item.RuleFor(x => x.VendorId).NotEmpty();
            item.RuleFor(x => x.VendorBranchId).NotEmpty();
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportStoreVendorBranchActions.Upsert
                    or ImportStoreVendorBranchActions.Update
                    or ImportStoreVendorBranchActions.Archive);
        });
    }
}
