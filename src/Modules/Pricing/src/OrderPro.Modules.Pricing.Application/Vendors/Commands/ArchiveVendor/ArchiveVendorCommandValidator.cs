using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;

internal sealed class ArchiveVendorCommandValidator : AbstractValidator<ArchiveVendorCommand>
{
    public ArchiveVendorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
