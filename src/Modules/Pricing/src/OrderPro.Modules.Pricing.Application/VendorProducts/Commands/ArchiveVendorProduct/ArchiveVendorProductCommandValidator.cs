using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;

internal sealed class ArchiveVendorProductCommandValidator : AbstractValidator<ArchiveVendorProductCommand>
{
    public ArchiveVendorProductCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
