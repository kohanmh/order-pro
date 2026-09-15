using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Commands.ToggleWishlist;

internal sealed class ToggleWishlistCommandValidator : AbstractValidator<ToggleWishlistCommand>
{
    public ToggleWishlistCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.ProductId).NotEmpty();
    }
}
