using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

internal sealed class UpdateVendorProductCommandValidator : AbstractValidator<UpdateVendorProductCommand>
{
    public UpdateVendorProductCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.MinimumQuantity)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MinimumQuantity.HasValue);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.VendorSku).MaximumLength(100);
    }
}
