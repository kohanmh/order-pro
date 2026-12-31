using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<AdminOrderItemResponse>> GetAdminOrderItemsByIdsAsync(Guid[] ids, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                l.[Id]                   AS {nameof(AdminOrderItemResponse.Id)},
                l.[OrderId]              AS {nameof(AdminOrderItemResponse.OrderId)},
                l.[ProductId]            AS {nameof(AdminOrderItemResponse.ProductId)},
                l.[VendorProductId]      AS {nameof(AdminOrderItemResponse.VendorProductId)},
                l.[VendorBranchId]       AS {nameof(AdminOrderItemResponse.VendorBranchId)},
                l.[Quantity]             AS {nameof(AdminOrderItemResponse.Quantity)},
                l.[UnitPriceMinorUnits]  AS {nameof(AdminOrderItemResponse.UnitPriceMinorUnits)},
                l.[DiscountMinorUnits]   AS {nameof(AdminOrderItemResponse.DiscountMinorUnits)},
                l.[TaxMinorUnits]        AS {nameof(AdminOrderItemResponse.TaxMinorUnits)},
                l.[Currency]             AS {nameof(AdminOrderItemResponse.Currency)},
                l.[ProductNameSnapshot]  AS {nameof(AdminOrderItemResponse.ProductNameSnapshot)},
                l.[ProductSkuSnapshot]   AS {nameof(AdminOrderItemResponse.ProductSkuSnapshot)}
            FROM [ordering].[OrderLines] AS l
            INNER JOIN [ordering].[Orders] AS o ON o.[Id] = l.[OrderId]
            WHERE l.[Id] IN @Ids;
            """;
        return executor.QueryAsync<AdminOrderItemResponse>(QueryConsistency.Strong, "ordering.admin.order-items-by-ids", sql, new { Ids = ids }, cancellationToken);
    }
}
