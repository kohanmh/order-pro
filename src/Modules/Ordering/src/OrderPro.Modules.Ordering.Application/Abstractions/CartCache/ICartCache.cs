using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

namespace OrderPro.Modules.Ordering.Application.Abstractions.CartCache;

public interface ICartCache
{
    Task<CartResponse?> GetAsync(
        Guid userId,
        Guid cartId,
        CancellationToken cancellationToken = default);

    Task SetAsync(
        Guid userId,
        CartResponse cart,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        Guid userId,
        Guid cartId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CartListItemResponse>?> GetStoreCartsAsync(
        Guid userId,
        Guid storeId,
        CancellationToken cancellationToken = default);

    Task SetStoreCartsAsync(
        Guid userId,
        Guid storeId,
        IReadOnlyList<CartListItemResponse> carts,
        CancellationToken cancellationToken = default);

    Task RemoveStoreCartsAsync(
        Guid userId,
        Guid storeId,
        CancellationToken cancellationToken = default);
}
