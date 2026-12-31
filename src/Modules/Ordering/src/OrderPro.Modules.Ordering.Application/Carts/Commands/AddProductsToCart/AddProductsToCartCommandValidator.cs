using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

internal sealed class AddProductsToCartCommandValidator : AbstractValidator<AddProductsToCartCommand>
{
    public AddProductsToCartCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.BearerToken).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Lines)
            .NotEmpty()
            .Must(x => x.Count <= 500)
            .WithMessage("Maximum 500 lines are allowed.")
            .Must(lines => lines.All(l => l.ProductId != Guid.Empty && l.Quantity > 0))
            .WithMessage("All lines must have a valid ProductId and a positive quantity.");
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
