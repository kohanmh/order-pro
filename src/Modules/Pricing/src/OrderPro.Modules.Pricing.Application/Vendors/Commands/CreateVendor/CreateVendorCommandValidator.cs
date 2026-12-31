using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;

internal sealed class CreateVendorCommandValidator : AbstractValidator<CreateVendorCommand>
{
    public CreateVendorCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.Address).MaximumLength(4000);
        RuleFor(x => x.EconomicCode).MaximumLength(50);
        RuleFor(x => x.ImagePath).MaximumLength(1000);
    }
}
