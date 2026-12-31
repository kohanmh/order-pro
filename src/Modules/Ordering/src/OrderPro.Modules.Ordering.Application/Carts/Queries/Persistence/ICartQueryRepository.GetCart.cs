using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

internal partial interface ICartQueryRepository
{
    Task<(CartReadRow? cart, IReadOnlyList<CartItemReadRow> items)> GetCartAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken);
}
