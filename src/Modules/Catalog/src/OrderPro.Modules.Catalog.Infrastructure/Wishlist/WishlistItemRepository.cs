using OrderPro.Modules.Catalog.Domain.WishlistItems;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.Infrastructure.Wishlist;

internal sealed class WishlistItemRepository(CatalogDbContext context) : IWishlistItemRepository
{
    public Task<WishlistItem?> GetAsync(
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken = default) =>
        context.WishlistItems.FirstOrDefaultAsync(
            x => x.UserId == userId && x.ProductId == productId,
            cancellationToken);

    public Task<WishlistItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.WishlistItems.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(WishlistItem item) => context.WishlistItems.Add(item);

    public void Delete(WishlistItem item) => context.WishlistItems.Remove(item);
}
