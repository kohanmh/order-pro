using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts.Queries;

internal sealed partial class CartQueryRepository
{
    public Task<(CartScope? Scope, CurrentCartItem[] Items)> LoadDiscountScopeAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT c.CustomerId, c.StoreId, c.CouponCodes, c.RowVersion
            FROM [ordering].Carts AS c
            WHERE c.Id = @CartId AND c.UserId = @ActorUserId;

            SELECT i.Id, i.ProductId, i.VendorProductId, i.VendorBranchId, i.Quantity
            FROM [ordering].CartItems AS i
            WHERE i.CartId = @CartId;
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.cart.discount-scope", sql, new { CartId = cartId, ActorUserId = actorUserId },
            QueryResultSet.Read<CartScope>().Select(static rows => rows.SingleOrDefault())
                .Then(QueryResultSet.Read<CurrentCartItem>()).Select(static x => (x.First, x.First is null ? [] : x.Next.ToArray())), cancellationToken);
    }
}
