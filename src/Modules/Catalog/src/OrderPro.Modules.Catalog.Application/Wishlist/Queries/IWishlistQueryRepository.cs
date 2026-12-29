using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries;

internal interface IWishlistQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<GetAdminWishlistItemsQueryHandler.WishlistItemRow> Items)> GetAdminWishlistItemsAsync(string? search, Guid[] matchedUserIds, Guid? userId, Guid? productId, int page, int pageSize, CancellationToken cancellationToken);

    Task<Guid[]> LoadWishlistIdsAsync(Guid userId, CancellationToken cancellationToken);
}
