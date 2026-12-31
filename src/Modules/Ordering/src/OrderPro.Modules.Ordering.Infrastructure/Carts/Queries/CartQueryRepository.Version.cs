using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts.Queries;

internal sealed partial class CartQueryRepository
{
    public Task<byte[]?> GetOwnedVersionAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<byte[]>(QueryConsistency.Strong, "ordering.cart.owned-version",
            "SELECT RowVersion FROM [ordering].Carts WHERE Id = @CartId AND UserId = @ActorUserId",
            new { CartId = cartId, ActorUserId = actorUserId }, cancellationToken);
}
