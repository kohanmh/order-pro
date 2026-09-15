using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendorBranch;

internal sealed class CreateVendorBranchCommandValidator : AbstractValidator<CreateVendorBranchCommand>
{
    public CreateVendorBranchCommandValidator()
    {
        RuleFor(x => x.VendorId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(4000);
    }
}
