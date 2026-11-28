using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Ordering.Application.Abstractions.CartCache;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts;

internal sealed class CartCache(ICacheService cache) : ICartCache
{
    private static readonly TimeSpan Expiration = TimeSpan.FromMinutes(15);

    public async Task<CartResponse?> GetAsync(Guid userId, Guid cartId, CancellationToken cancellationToken = default) =>
            await cache.GetAsync<CartResponse>(CartKey(userId, cartId), cancellationToken);

    public Task SetAsync(Guid userId, CartResponse cart, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cart);

        return cache.SetAsync(CartKey(userId, cart.Id), cart, Expiration, cancellationToken);
    }

    public async Task RemoveAsync(Guid userId, Guid cartId, CancellationToken cancellationToken = default) =>
        await cache.RemoveAsync(CartKey(userId, cartId), cancellationToken);

    public async Task<IReadOnlyList<CartListItemResponse>?> GetStoreCartsAsync(Guid userId, Guid storeId, CancellationToken cancellationToken = default) =>
        await cache.GetAsync<CartListItemResponse[]>(StoreCartsKey(userId, storeId), cancellationToken);

    public Task SetStoreCartsAsync(Guid userId, Guid storeId, IReadOnlyList<CartListItemResponse> carts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(carts);

        return cache.SetAsync(StoreCartsKey(userId, storeId), carts.ToArray(), Expiration, cancellationToken);
    }

    public async Task RemoveStoreCartsAsync(Guid userId, Guid storeId, CancellationToken cancellationToken = default) =>
        await cache.RemoveAsync(StoreCartsKey(userId, storeId), cancellationToken);

    private static string CartKey(Guid userId, Guid cartId) =>
        $"ordering:cart:{userId:D}:{cartId:D}:v1";

    private static string StoreCartsKey(Guid userId, Guid storeId) =>
        $"ordering:carts:{userId:D}:{storeId:D}:v1";
}
