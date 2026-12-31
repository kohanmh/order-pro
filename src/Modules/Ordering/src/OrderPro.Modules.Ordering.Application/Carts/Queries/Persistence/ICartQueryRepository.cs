using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

internal partial interface ICartQueryRepository : IQueryRepository
{
    Task<bool> IsOwnedAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken);
    Task<CartCountResponse> CountAsync(Guid cartId, CancellationToken cancellationToken);
}
