using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.VendorBranches.Commands.ArchiveVendorBranch;

internal sealed class ArchiveVendorBranchCommandValidator : AbstractValidator<ArchiveVendorBranchCommand>
{
    public ArchiveVendorBranchCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
