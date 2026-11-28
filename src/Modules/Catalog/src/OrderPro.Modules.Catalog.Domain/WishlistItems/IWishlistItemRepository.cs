namespace OrderPro.Modules.Catalog.Domain.WishlistItems;

public interface IWishlistItemRepository
{
    Task<WishlistItem?> GetAsync(Guid userId, Guid productId, CancellationToken cancellationToken = default);

    Task<WishlistItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(WishlistItem item);
    void Delete(WishlistItem item);
}
