using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Commands.DeleteAdminWishlistItem;

internal sealed class DeleteAdminWishlistItemCommandValidator : AbstractValidator<DeleteAdminWishlistItemCommand>
{
    public DeleteAdminWishlistItemCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
