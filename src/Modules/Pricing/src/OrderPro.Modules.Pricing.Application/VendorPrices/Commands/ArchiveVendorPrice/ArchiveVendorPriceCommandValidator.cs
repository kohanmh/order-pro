using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ArchiveVendorPrice;

internal sealed class ArchiveVendorPriceCommandValidator : AbstractValidator<ArchiveVendorPriceCommand>
{
    public ArchiveVendorPriceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
