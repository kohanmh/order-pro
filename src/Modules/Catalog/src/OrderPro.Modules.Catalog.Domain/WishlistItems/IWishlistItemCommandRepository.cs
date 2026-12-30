namespace OrderPro.Modules.Catalog.Domain.WishlistItems;

public interface IWishlistItemCommandRepository : IGenericCommandRepository<WishlistItem, Guid>
{
    Task<WishlistItem?> GetAsync(Guid userId, Guid productId, CancellationToken cancellationToken = default);

}
