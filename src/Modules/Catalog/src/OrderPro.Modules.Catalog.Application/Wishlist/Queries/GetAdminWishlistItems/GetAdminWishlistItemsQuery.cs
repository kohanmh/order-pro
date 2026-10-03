using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

public sealed record GetAdminWishlistItemsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? UserId = null,
    Guid? ProductId = null,
    string AccessToken = "") : IQuery<PaginatedResult<WishlistItemAdminResponse>>;

public sealed record WishlistNamedRef(Guid Id, string Name);

public sealed record WishlistItemAdminResponse(
    Guid Id,
    DateTime CreatedAtUtc,
    WishlistNamedRef User,
    WishlistNamedRef Product);
