using LineRow = OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder.GetVendorOrderQueryHandler.LineRow;
using VendorOrderRow = OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder.GetVendorOrderQueryHandler.VendorOrderRow;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;


namespace OrderPro.Modules.Ordering.Infrastructure.VendorOrders.Queries;

internal sealed partial class VendorOrdersQueryRepository
{
    public Task<(GetVendorOrderQueryHandler.VendorOrderRow? row, IReadOnlyList<GetVendorOrderQueryHandler.LineRow> lines)> GetVendorOrderAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                v.[Id] AS {nameof(VendorOrderRow.Id)},
                v.[OrderId] AS {nameof(VendorOrderRow.OrderId)},
                v.[VendorBranchId] AS {nameof(VendorOrderRow.VendorBranchId)},
                v.[Status] AS {nameof(VendorOrderRow.Status)},
                v.[PaymentMethodId] AS {nameof(VendorOrderRow.PaymentMethodId)},
                v.[DeliveryMethodId] AS {nameof(VendorOrderRow.DeliveryMethodId)},
                v.[Notes] AS {nameof(VendorOrderRow.Notes)},
                v.[SubtotalMinorUnits] AS {nameof(VendorOrderRow.SubtotalMinorUnits)},
                v.[DiscountMinorUnits] AS {nameof(VendorOrderRow.DiscountMinorUnits)},
                v.[TaxMinorUnits] AS {nameof(VendorOrderRow.TaxMinorUnits)},
                v.[TotalMinorUnits] AS {nameof(VendorOrderRow.TotalMinorUnits)},
                v.[CreatedAtUtc] AS {nameof(VendorOrderRow.CreatedAtUtc)},
                v.[UpdatedAtUtc] AS {nameof(VendorOrderRow.UpdatedAtUtc)},
                v.[RowVersion] AS {nameof(VendorOrderRow.RowVersion)},
                pm.[Name] AS {nameof(VendorOrderRow.PaymentMethodName)},
                dm.[Name] AS {nameof(VendorOrderRow.DeliveryMethodName)},
                o.[Status] AS {nameof(VendorOrderRow.OrderStatus)},
                o.[Currency] AS {nameof(VendorOrderRow.Currency)},
                o.[UserId] AS {nameof(VendorOrderRow.UserId)},
                o.[CustomerId] AS {nameof(VendorOrderRow.CustomerId)},
                o.[StoreId] AS {nameof(VendorOrderRow.StoreId)},
                o.[CustomerNameSnapshot] AS {nameof(VendorOrderRow.CustomerName)},
                o.[StoreNameSnapshot] AS {nameof(VendorOrderRow.StoreName)},
                o.[RecipientNameSnapshot] AS {nameof(VendorOrderRow.RecipientNameSnapshot)},
                o.[RecipientPhoneSnapshot] AS {nameof(VendorOrderRow.RecipientPhoneSnapshot)},
                o.[DeliveryAddressSnapshot] AS {nameof(VendorOrderRow.DeliveryAddressSnapshot)}
            FROM [ordering].[VendorOrders] AS v
            LEFT JOIN [ordering].[PaymentMethods] AS pm ON pm.[Id] = v.[PaymentMethodId]
            LEFT JOIN [ordering].[DeliveryMethods] AS dm ON dm.[Id] = v.[DeliveryMethodId]
            LEFT JOIN [ordering].[Orders] AS o ON o.[Id] = v.[OrderId]
            WHERE v.[Id] = @Id;

            SELECT
                l.[Id] AS {nameof(LineRow.Id)},
                l.[ProductId] AS {nameof(LineRow.ProductId)},
                l.[VendorProductId] AS {nameof(LineRow.VendorProductId)},
                l.[PriceId] AS {nameof(LineRow.PriceId)},
                l.[Quantity] AS {nameof(LineRow.Quantity)},
                l.[UnitPriceMinorUnits] AS {nameof(LineRow.UnitPriceMinorUnits)},
                l.[UnitCostMinorUnits] AS {nameof(LineRow.UnitCostMinorUnits)},
                l.[DiscountMinorUnits] AS {nameof(LineRow.DiscountMinorUnits)},
                l.[TaxPercent] AS {nameof(LineRow.TaxPercent)},
                l.[TaxMinorUnits] AS {nameof(LineRow.TaxMinorUnits)},
                l.[Currency] AS {nameof(LineRow.Currency)},
                l.[PricingSource] AS {nameof(LineRow.PricingSource)},
                l.[PricingReference] AS {nameof(LineRow.PricingReference)},
                l.[ProductNameSnapshot] AS {nameof(LineRow.ProductNameSnapshot)},
                l.[ProductSkuSnapshot] AS {nameof(LineRow.ProductSkuSnapshot)},
                l.[UnitSnapshot] AS {nameof(LineRow.UnitSnapshot)},
                l.[PricedAtUtc] AS {nameof(LineRow.PricedAtUtc)},
                l.[PriceValidFromUtc] AS {nameof(LineRow.PriceValidFromUtc)},
                l.[PriceValidUntilUtc] AS {nameof(LineRow.PriceValidUntilUtc)},
                l.[FulfilledQuantity] AS {nameof(LineRow.FulfilledQuantity)},
                l.[BackorderedQuantity] AS {nameof(LineRow.BackorderedQuantity)},
                l.[DamagedQuantity] AS {nameof(LineRow.DamagedQuantity)}
            FROM [ordering].[OrderLines] AS l
            INNER JOIN [ordering].[VendorOrders] AS v
                ON v.[OrderId] = l.[OrderId]
               AND v.[VendorBranchId] = l.[VendorBranchId]
            WHERE v.[Id] = @Id
            ORDER BY l.[Id];
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.vendororders.getvendororder", sql, new { Id = id },
            QueryResultSet.Read<GetVendorOrderQueryHandler.VendorOrderRow>().Select(static rows => rows.SingleOrDefault()).Then(QueryResultSet.Read<GetVendorOrderQueryHandler.LineRow>()), cancellationToken);
    }
}
