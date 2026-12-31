using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

internal partial interface ICartQueryRepository
{
    Task<(CartScope? Scope, CurrentCartItem[] Items)> LoadDiscountScopeAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken);
}
