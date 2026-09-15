using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

public sealed record GetWishlistQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId) : IQuery<IReadOnlyList<ProductCardResponse>>;
