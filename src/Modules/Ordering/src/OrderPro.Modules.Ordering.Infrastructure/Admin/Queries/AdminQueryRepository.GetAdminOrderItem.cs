using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<AdminOrderItemResponse?> GetAdminOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                l.Id,
                l.OrderId,
                l.ProductId,
                l.VendorProductId,
                l.VendorBranchId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.DiscountMinorUnits,
                l.TaxMinorUnits,
                l.Currency,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot
            FROM [ordering].OrderLines AS l
            INNER JOIN [ordering].Orders AS o ON o.Id = l.OrderId
            WHERE l.Id = @OrderItemId;
            """;
        return executor.QuerySingleOrDefaultAsync<AdminOrderItemResponse>(QueryConsistency.Strong, "ordering.admin.order-item", sql, new { OrderItemId = orderItemId }, cancellationToken);
    }
}
