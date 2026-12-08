using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;

namespace OrderPro.Modules.Ordering.Domain.Carts;

public interface ICartRepository
{
    Task<Cart?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    Task<Cart?> GetByOwnerScopeAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default);

    Task<CartItem?> GetItemByOfferAsync(
        Guid cartId,
        Guid productId,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default);

    Task<CartItem?> GetItemByVendorProductAsync(
        Guid cartId,
        Guid vendorProductId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default);

    void Insert(Cart cart);

    void InsertItem(CartItem item);

    void RemoveItem(CartItem item);

    void RemoveItems(IEnumerable<CartItem> items);

    Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
        Guid cartId,
        Guid vendorBranchId,
        CancellationToken cancellationToken = default);

    void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice);
}
