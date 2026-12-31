using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<AdminOrderItemResponse>> GetAdminOrderItemsAsync(Guid? orderId, string? search, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (250)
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
            WHERE (@OrderId IS NULL OR l.OrderId = @OrderId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.OrderId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.ProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.VendorProductId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), l.VendorBranchId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductNameSnapshot, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(l.ProductSkuSnapshot, N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY l.Id;
            """;
        return executor.QueryAsync<AdminOrderItemResponse>(QueryConsistency.Strong, "ordering.admin.order-items", sql, new { OrderId = orderId, Search = search }, cancellationToken);
    }
}
