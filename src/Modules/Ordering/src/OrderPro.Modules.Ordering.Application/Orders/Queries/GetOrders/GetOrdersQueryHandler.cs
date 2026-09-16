using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

internal sealed class GetOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetOrdersQuery, IReadOnlyList<OrderResponse>>
{
    public async Task<Result<IReadOnlyList<OrderResponse>>> Handle(
        GetOrdersQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<OrderResponse>>(OrderingErrors.ActorRequired);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string orderSql =
            """
            SELECT TOP (500)
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.Status,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.CustomerNameSnapshot,
                o.StoreNameSnapshot,
                o.VendorNameSnapshot,
                o.DeliveryAddressSnapshot,
                o.RecipientNameSnapshot,
                o.RecipientPhoneSnapshot
            FROM [ordering].Orders AS o
            WHERE o.UserId = @ActorUserId
              AND (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId)
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC;
            """;

        List<OrderRow> orders = (await connection.QueryAsync<OrderRow>(
            orderSql,
            new { request.ActorUserId, request.CustomerId, request.StoreId })).AsList();

        if (orders.Count == 0)
        {
            return Array.Empty<OrderResponse>();
        }

        Guid[] orderIds = orders.Select(x => x.Id).ToArray();
        const string lineSql =
            """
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
                l.TaxMinorUnits
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId IN @OrderIds
            ORDER BY l.Id;
            """;

        List<OrderLineRow> lines =
            (await connection.QueryAsync<OrderLineRow>(lineSql, new { OrderIds = orderIds })).AsList();
        ILookup<Guid, OrderLineRow> grouped = lines.ToLookup(x => x.OrderId);

        return orders.Select(order => OrderResponseFactory.Create(
            order,
            grouped[order.Id].Select(OrderResponseFactory.MapLine).ToArray())).ToArray();
    }
}
