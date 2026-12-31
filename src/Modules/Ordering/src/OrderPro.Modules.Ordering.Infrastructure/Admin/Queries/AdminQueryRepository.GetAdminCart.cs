using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCart;


namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<(GetAdminCartQueryHandler.CartRow? cart, IReadOnlyList<GetAdminCartQueryHandler.ItemRow> itemRows)> GetAdminCartAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                c.Id,
                c.UserId,
                c.CustomerId,
                c.StoreId,
                c.CouponCodes,
                c.CreatedAtUtc,
                c.UpdatedAtUtc,
                c.RowVersion
            FROM [ordering].Carts AS c
            WHERE c.Id = @Id;

            SELECT
                i.Id,
                i.ProductId,
                i.VendorProductId,
                i.VendorId,
                i.VendorBranchId,
                i.PriceId,
                i.Quantity,
                i.ProductMinimumQuantity,
                i.ProductMaximumQuantity,
                i.PackSize,
                i.OfferMinimumQuantity,
                i.UnitPriceMinorUnits,
                i.Currency,
                i.PricedAtUtc,
                i.PriceValidFromUtc,
                i.PriceValidUntilUtc,
                i.RowVersion
            FROM [ordering].CartItems AS i
            WHERE i.CartId = @Id
            ORDER BY i.VendorId, i.Id;
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.admin.getadmincart", sql, new { Id = id },
            QueryResultSet.Read<GetAdminCartQueryHandler.CartRow>().Select(static rows => rows.SingleOrDefault()).Then(QueryResultSet.Read<GetAdminCartQueryHandler.ItemRow>()), cancellationToken);
    }
}
