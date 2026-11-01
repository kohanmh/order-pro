using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

internal sealed class GetOrderQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerRuleClient customerRules)
    : IQueryHandler<GetOrderQuery, OrderResponse>
{
    public async Task<Result<OrderResponse>> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderingErrors.ActorRequired);
        }

        if (request.OrderId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        if (!request.CustomerId.HasValue || request.CustomerId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderErrors.CustomerRequired);
        }

        if (!request.StoreId.HasValue || request.StoreId == Guid.Empty)
        {
            return Result.Failure<OrderResponse>(OrderErrors.StoreRequired);
        }

        Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
            request.CustomerId.Value,
            request.StoreId.Value,
            request.BearerToken,
            cancellationToken);
        if (audience.IsFailure)
        {
            return Result.Failure<OrderResponse>(audience.Error);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        const string sql =
            """
            SELECT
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
                l.TaxMinorUnits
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
                h.FromStatus,
                h.ToStatus,
                h.OccurredAtUtc
            FROM [ordering].OrderStatusHistory AS h
            WHERE h.OrderId = @OrderId
            ORDER BY h.OccurredAtUtc;
            """;

        var parameters = new
        {
            request.OrderId,
            request.ActorUserId,
            request.SessionActorUserId,
            request.CustomerId,
            request.StoreId,
            FilterByCreator = request.FilterByCreator ? 1 : 0
        };

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(sql, parameters);
        OrderRow? order = await grid.ReadSingleOrDefaultAsync<OrderRow>();
        if (order is null)
        {
            return Result.Failure<OrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        List<OrderLineRow> lines = (await grid.ReadAsync<OrderLineRow>()).AsList();
        VendorNamesRow? vendor = await grid.ReadSingleOrDefaultAsync<VendorNamesRow>();
        List<OrderStatusLogResponse> logs = (await grid.ReadAsync<OrderStatusLogResponse>()).AsList();

        return OrderResponseFactory.Create(
            order,
            lines.Select(OrderResponseFactory.MapLine).ToArray(),
            vendor?.PaymentMethodName ?? string.Empty,
            vendor?.DeliveryMethodName ?? string.Empty,
            vendor?.Notes ?? string.Empty,
            logs);
    }

    private sealed record VendorNamesRow(string PaymentMethodName, string DeliveryMethodName, string Notes);
}
