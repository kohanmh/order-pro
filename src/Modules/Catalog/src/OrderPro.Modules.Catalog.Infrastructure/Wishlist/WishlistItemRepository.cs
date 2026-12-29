using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Domain.WishlistItems;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Wishlist;

internal sealed class WishlistItemRepository(CommandRepositoryContext<CatalogDbContext> session)
    : GenericCommandRepository<WishlistItem, Guid, CatalogDbContext>(session), IWishlistItemRepository
{
    public Task<WishlistItem?> GetAsync(
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<WishlistItem>(
            x => x.UserId == userId && x.ProductId == productId,
            cancellationToken);

    public override Task<WishlistItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<WishlistItem>(x => x.Id == id, cancellationToken);

    public void Insert(WishlistItem item) => Add(item);

}
