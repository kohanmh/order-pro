using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;

internal sealed class CreateVendorPriceCommandValidator : AbstractValidator<CreateVendorPriceCommand>
{
    public CreateVendorPriceCommandValidator()
    {
        RuleFor(x => x.VendorProductId).NotEmpty();
        RuleFor(x => x.MinimumQuantity).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.AccessToken).NotEmpty();
    }
}
