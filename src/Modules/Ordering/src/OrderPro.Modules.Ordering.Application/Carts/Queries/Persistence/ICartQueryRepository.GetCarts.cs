using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

internal partial interface ICartQueryRepository
{
    Task<(IReadOnlyList<CartReadRow> carts, IReadOnlyList<CartItemReadRow> items)> GetCartsAsync(Guid actorUserId, Guid? storeId, CancellationToken cancellationToken);
}
