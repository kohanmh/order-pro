using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Commands.ToggleWishlist;

public sealed record ToggleWishlistCommand(
    Guid UserId,
    Guid ProductId,
    Guid CustomerId,
    Guid StoreId) : ICommand<WishlistStateResponse>;

public sealed record WishlistStateResponse(Guid ProductId, bool IsWishlisted);
