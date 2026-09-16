namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

internal static class OrderResponseFactory
{
    public static string OrderNumber(DateTime createdAtUtc, Guid id) =>
        $"ORD-{createdAtUtc:yyyyMMdd}-{id.ToString("N")[..8].ToUpperInvariant()}";

    public static OrderResponse Create(
        OrderRow order,
        IReadOnlyList<OrderLineResponse> lines,
        string paymentMethodName = "",
        string deliveryMethodName = "",
        string notes = "",
        IReadOnlyList<OrderStatusLogResponse>? logs = null) =>
        new(
            order.Id,
            order.CustomerId,
            order.StoreId,
            order.Status,
            order.TotalMinorUnits,
            order.Currency,
            order.CreatedAtUtc,
            lines,
            OrderNumber(order.CreatedAtUtc, order.Id),
            order.SubtotalMinorUnits,
            order.DiscountMinorUnits,
            order.TaxMinorUnits,
            order.CustomerNameSnapshot,
            order.StoreNameSnapshot,
            order.VendorNameSnapshot,
            order.DeliveryAddressSnapshot,
            order.RecipientNameSnapshot,
            order.RecipientPhoneSnapshot,
            paymentMethodName,
            deliveryMethodName,
            notes,
            logs ?? []);

    public static OrderLineResponse MapLine(OrderLineRow line) =>
        new(
            line.Id,
            line.ProductId,
            line.VendorProductId,
            line.PriceId,
            line.Quantity,
            line.UnitPriceMinorUnits,
            line.Currency,
            line.PricedAtUtc,
            line.PriceValidFromUtc,
            line.PriceValidUntilUtc,
            line.ProductNameSnapshot,
            line.ProductSkuSnapshot,
            line.UnitSnapshot,
            line.VendorNameSnapshot,
            line.DiscountMinorUnits,
            line.TaxPercent,
            line.TaxMinorUnits,
            checked(line.UnitPriceMinorUnits * line.Quantity - line.DiscountMinorUnits + line.TaxMinorUnits));
}