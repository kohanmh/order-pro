using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

internal sealed class MapStoreVendorBranchCommandValidator : AbstractValidator<MapStoreVendorBranchCommand>
{
    public MapStoreVendorBranchCommandValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.ActualBranchVendorId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(IdempotencyKey.MaxLength);
    }
}
