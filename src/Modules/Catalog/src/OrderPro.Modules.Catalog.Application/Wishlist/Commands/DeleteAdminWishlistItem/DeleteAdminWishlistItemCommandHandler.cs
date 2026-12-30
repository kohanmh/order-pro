using OrderPro.Modules.Catalog.Domain.WishlistItems;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Commands.DeleteAdminWishlistItem;

internal sealed class DeleteAdminWishlistItemCommandHandler(
    IWishlistItemCommandRepository wishlistItemRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteAdminWishlistItemCommand>
{
    public async Task<Result> Handle(DeleteAdminWishlistItemCommand request, CancellationToken cancellationToken)
    {
        WishlistItem? item = await wishlistItemRepository.GetByIdAsync(request.Id, cancellationToken);
        if (item is null)
        {
            return Result.Success();
        }

        wishlistItemRepository.Delete(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
