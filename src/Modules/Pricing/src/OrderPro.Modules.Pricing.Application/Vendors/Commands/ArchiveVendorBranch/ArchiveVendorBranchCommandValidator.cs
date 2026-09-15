using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendorBranch;

internal sealed class ArchiveVendorBranchCommandValidator : AbstractValidator<ArchiveVendorBranchCommand>
{
    public ArchiveVendorBranchCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
