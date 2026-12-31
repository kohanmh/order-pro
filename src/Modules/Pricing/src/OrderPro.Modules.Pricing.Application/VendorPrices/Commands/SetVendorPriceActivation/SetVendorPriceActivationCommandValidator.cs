using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;

internal sealed class SetVendorPriceActivationCommandValidator : AbstractValidator<SetVendorPriceActivationCommand>
{
    public SetVendorPriceActivationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
