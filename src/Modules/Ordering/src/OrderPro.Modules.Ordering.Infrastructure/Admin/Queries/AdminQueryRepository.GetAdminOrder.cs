using StatusHistoryRow = OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder.GetAdminOrderQueryHandler.StatusHistoryRow;
using LineRow = OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder.GetAdminOrderQueryHandler.LineRow;
using OrderRow = OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder.GetAdminOrderQueryHandler.OrderRow;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder;


namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<(GetAdminOrderQueryHandler.OrderRow? order, IReadOnlyList<GetAdminOrderQueryHandler.LineRow> lineRows, IReadOnlyList<GetAdminOrderQueryHandler.StatusHistoryRow> historyRows)> GetAdminOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                o.[Id]                      AS {nameof(OrderRow.Id)},
                o.[CustomerId]              AS {nameof(OrderRow.CustomerId)},
                o.[UserId]                  AS {nameof(OrderRow.UserId)},
                o.[StoreId]                 AS {nameof(OrderRow.StoreId)},
                o.[Status]                  AS {nameof(OrderRow.Status)},
                o.[SubtotalMinorUnits]      AS {nameof(OrderRow.SubtotalMinorUnits)},
                o.[DiscountMinorUnits]      AS {nameof(OrderRow.DiscountMinorUnits)},
                o.[TaxMinorUnits]           AS {nameof(OrderRow.TaxMinorUnits)},
                o.[TotalMinorUnits]         AS {nameof(OrderRow.TotalMinorUnits)},
                o.[Currency]                AS {nameof(OrderRow.Currency)},
                o.[CreatedAtUtc]            AS {nameof(OrderRow.CreatedAtUtc)},
                o.[DiscountReservationId]   AS {nameof(OrderRow.DiscountReservationId)},
                o.[RowVersion]              AS {nameof(OrderRow.RowVersion)},
                o.[CustomerNameSnapshot]    AS {nameof(OrderRow.CustomerNameSnapshot)},
                o.[StoreNameSnapshot]       AS {nameof(OrderRow.StoreNameSnapshot)},
                o.[VendorNameSnapshot]      AS {nameof(OrderRow.VendorNameSnapshot)},
                o.[RecipientNameSnapshot]   AS {nameof(OrderRow.RecipientNameSnapshot)},
                o.[RecipientPhoneSnapshot]  AS {nameof(OrderRow.RecipientPhoneSnapshot)},
                o.[DeliveryAddressSnapshot] AS {nameof(OrderRow.DeliveryAddressSnapshot)}
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;

            SELECT
                l.[Id]                      AS {nameof(LineRow.Id)},
                l.[ProductId]               AS {nameof(LineRow.ProductId)},
                l.[VendorProductId]         AS {nameof(LineRow.VendorProductId)},
                l.[VendorBranchId]          AS {nameof(LineRow.VendorBranchId)},
                l.[PriceId]                 AS {nameof(LineRow.PriceId)},
                l.[Quantity]                AS {nameof(LineRow.Quantity)},
                l.[UnitPriceMinorUnits]     AS {nameof(LineRow.UnitPriceMinorUnits)},
                l.[UnitCostMinorUnits]      AS {nameof(LineRow.UnitCostMinorUnits)},
                l.[DiscountMinorUnits]      AS {nameof(LineRow.DiscountMinorUnits)},
                l.[TaxPercent]              AS {nameof(LineRow.TaxPercent)},
                l.[TaxMinorUnits]           AS {nameof(LineRow.TaxMinorUnits)},
                l.[Currency]                AS {nameof(LineRow.Currency)},
                l.[PricingSource]           AS {nameof(LineRow.PricingSource)},
                l.[PricingReference]        AS {nameof(LineRow.PricingReference)},
                l.[ProductNameSnapshot]     AS {nameof(LineRow.ProductNameSnapshot)},
                l.[ProductSkuSnapshot]      AS {nameof(LineRow.ProductSkuSnapshot)},
                l.[UnitSnapshot]            AS {nameof(LineRow.UnitSnapshot)},
                l.[VendorNameSnapshot]      AS {nameof(LineRow.VendorNameSnapshot)},
                l.[PricedAtUtc]             AS {nameof(LineRow.PricedAtUtc)},
                l.[PriceValidFromUtc]       AS {nameof(LineRow.PriceValidFromUtc)},
                l.[PriceValidUntilUtc]      AS {nameof(LineRow.PriceValidUntilUtc)},
                l.[FulfilledQuantity]       AS {nameof(LineRow.FulfilledQuantity)},
                l.[BackorderedQuantity]     AS {nameof(LineRow.BackorderedQuantity)},
                l.[DamagedQuantity]         AS {nameof(LineRow.DamagedQuantity)}
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId = @OrderId
            ORDER BY l.VendorBranchId, l.Id;

            SELECT
                h.[Id]                AS {nameof(StatusHistoryRow.Id)},
                h.[FromStatus]        AS {nameof(StatusHistoryRow.FromStatus)},
                h.[ToStatus]          AS {nameof(StatusHistoryRow.ToStatus)},
                h.[OccurredAtUtc]     AS {nameof(StatusHistoryRow.OccurredAtUtc)}
            FROM [ordering].OrderStatusHistory AS h
            WHERE h.OrderId = @OrderId
            ORDER BY h.OccurredAtUtc, h.Id;
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.admin.getadminorder", sql, new { OrderId = orderId },
            QueryResultSet.Read<GetAdminOrderQueryHandler.OrderRow>().Select(static rows => rows.SingleOrDefault()).Then(QueryResultSet.Read<GetAdminOrderQueryHandler.LineRow>()).Then(QueryResultSet.Read<GetAdminOrderQueryHandler.StatusHistoryRow>()).Select(static value => (value.First.First, value.First.Next, value.Next)), cancellationToken);
    }
}
