using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

public sealed record GetAdminWishlistItemsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? UserId = null,
    Guid? ProductId = null) : IQuery<PaginatedResult<WishlistItemAdminResponse>>;

public sealed record WishlistItemAdminResponse(
    Guid Id,
    Guid UserId,
    Guid ProductId,
    DateTime CreatedAtUtc);
