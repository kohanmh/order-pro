using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreVendorBranch;

internal sealed class RemoveStoreVendorBranchCommandValidator : AbstractValidator<RemoveStoreVendorBranchCommand>
{
    public RemoveStoreVendorBranchCommandValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
