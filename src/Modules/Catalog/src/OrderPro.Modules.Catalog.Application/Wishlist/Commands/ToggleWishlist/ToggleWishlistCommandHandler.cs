using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.WishlistItems;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Commands.ToggleWishlist;

internal sealed class ToggleWishlistCommandHandler(
    IProductCommandRepository productRepository,
    IWishlistItemCommandRepository wishlistItemRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ToggleWishlistCommand, WishlistStateResponse>
{
    public async Task<Result<WishlistStateResponse>> Handle(
        ToggleWishlistCommand request,
        CancellationToken cancellationToken)
    {
        if (!await productRepository.IsActiveAsync(request.ProductId, cancellationToken))
        {
            return Result.Failure<WishlistStateResponse>(WishlistItemErrors.ProductNotFound(request.ProductId));
        }

        WishlistItem? existing = await wishlistItemRepository.GetAsync(
            request.UserId,
            request.ProductId,
            cancellationToken);

        bool isWishlisted;
        if (existing is null)
        {
            Result<WishlistItem> created = WishlistItem.Create(
                request.UserId,
                request.ProductId,
                dateTimeProvider.UtcNow);
            if (created.IsFailure)
            {
                return Result.Failure<WishlistStateResponse>(created.Error);
            }

            wishlistItemRepository.Add(created.Value);
            isWishlisted = true;
        }
        else
        {
            wishlistItemRepository.Delete(existing);
            isWishlisted = false;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new WishlistStateResponse(request.ProductId, isWishlisted);
    }
}
