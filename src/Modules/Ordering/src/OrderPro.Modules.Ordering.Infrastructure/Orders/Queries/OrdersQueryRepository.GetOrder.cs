using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using VendorNamesRow = OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder.GetOrderQueryHandler.VendorNamesRow;
using StatusLogRow = OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder.GetOrderQueryHandler.StatusLogRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository
{
    public Task<(OrderRow? Header, IReadOnlyList<OrderLineRow> Lines, VendorNamesRow? Vendor, IReadOnlyList<StatusLogRow> Logs)> GetOrderAsync(GetOrderQuery request, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.[Id],
                o.[CustomerId],
                o.[StoreId],
                o.[Status],
                o.[TotalMinorUnits],
                o.[Currency],
                o.[CreatedAtUtc],
                o.[SubtotalMinorUnits],
                o.[DiscountMinorUnits],
                o.[TaxMinorUnits],
                o.[CustomerNameSnapshot],
                o.[StoreNameSnapshot],
                o.[VendorNameSnapshot],
                o.[DeliveryAddressSnapshot],
                o.[RecipientNameSnapshot],
                o.[RecipientPhoneSnapshot],
                o.[CreatedByUserId],
                o.[UserId]
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId
              AND (@FilterByCreator = 0 OR (
                    o.CreatedByUserId = @ActorUserId
                    OR (
                        o.CreatedByUserId IS NULL
                        AND (o.UserId = @ActorUserId OR o.UserId = @SessionActorUserId)
                    )
                  ))
              AND o.CustomerId = @CustomerId
              AND o.StoreId = @StoreId;

            SELECT
                l.Id,
                l.OrderId,
                l.ProductId,
                l.VendorProductId,
                l.PriceId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.Currency,
                l.PricedAtUtc,
                l.PriceValidFromUtc,
                l.PriceValidUntilUtc,
                l.ProductNameSnapshot,
                l.ProductSkuSnapshot,
                l.UnitSnapshot,
                l.VendorNameSnapshot,
                l.DiscountMinorUnits,
                l.TaxPercent,
                l.TaxMinorUnits,
                l.PricingSource,
                l.PricingReference
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId = @OrderId
            ORDER BY l.Id;

            SELECT TOP (1)
                ISNULL(pm.Name, '') AS PaymentMethodName,
                ISNULL(dm.Name, '') AS DeliveryMethodName,
                ISNULL(vo.Notes, '') AS Notes
            FROM [ordering].VendorOrders AS vo
            LEFT JOIN [ordering].PaymentMethods AS pm ON pm.Id = vo.PaymentMethodId
            LEFT JOIN [ordering].DeliveryMethods AS dm ON dm.Id = vo.DeliveryMethodId
            WHERE vo.OrderId = @OrderId
            ORDER BY vo.CreatedAtUtc;

            SELECT
                h.[FromStatus],
                h.[ToStatus],
                h.[OccurredAtUtc]
            FROM [ordering].OrderStatusHistory AS h
            WHERE h.[OrderId] = @OrderId
            ORDER BY h.[OccurredAtUtc];
            """;
        var parameters = new { request.OrderId, request.ActorUserId, request.SessionActorUserId, request.CustomerId, request.StoreId, FilterByCreator = request.FilterByCreator ? 1 : 0 };
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.orders.detail", sql, parameters,
            QueryResultSet.Read<OrderRow>().Select(static rows => rows.SingleOrDefault())
                .Then(QueryResultSet.Read<OrderLineRow>())
                .Then(QueryResultSet.Read<VendorNamesRow>().Select(static rows => rows.SingleOrDefault()))
                .Then(QueryResultSet.Read<StatusLogRow>())
                .Select(static value => (value.First.First.First, value.First.First.Next, value.First.Next, value.Next)), cancellationToken);
    }
}
