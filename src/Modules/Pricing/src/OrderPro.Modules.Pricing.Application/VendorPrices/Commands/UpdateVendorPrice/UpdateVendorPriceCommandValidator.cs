using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;

internal sealed class UpdateVendorPriceCommandValidator : AbstractValidator<UpdateVendorPriceCommand>
{
    public UpdateVendorPriceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.VendorProductId).NotEmpty();
        RuleFor(x => x.MinimumQuantity).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.AccessToken).NotEmpty();
    }
}
