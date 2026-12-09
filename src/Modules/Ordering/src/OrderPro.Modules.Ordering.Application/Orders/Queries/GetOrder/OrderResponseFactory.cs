using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

internal static class OrderResponseFactory
{
    public static string OrderNumber(DateTime createdAtUtc, Guid id) =>
        $"ORD-{createdAtUtc:yyyyMMdd}-{id.ToString("N")[..8].ToUpperInvariant()}";

    public static OrderResponse Create(
        OrderRow order,
        IReadOnlyList<OrderLineResponse> lines,
        string paymentMethodName,
        string deliveryMethodName,
        string notes,
        IReadOnlyList<OrderStatusLogResponse> logs,
        OrderCreatorResponse? creator) =>
        new(
            order.Id,
            order.CustomerId,
            order.StoreId,
            OrderStatusParser.ToWire(order.Status),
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
            logs,
            creator);

    public static OrderLineResponse MapLine(OrderLineRow line)
    {
        string unit = line.UnitSnapshot ?? string.Empty;
        bool gift = string.Equals(line.PricingSource, "volume_gift", StringComparison.Ordinal);
        return new(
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
            unit,
            OrderUnitDisplay.ToFa(unit),
            line.VendorNameSnapshot,
            line.DiscountMinorUnits,
            line.TaxPercent,
            line.TaxMinorUnits,
            checked(line.UnitPriceMinorUnits * line.Quantity - line.DiscountMinorUnits + line.TaxMinorUnits),
            gift,
            gift ? line.PricingReference : null);
    }

    public static Guid ResolveCreatorUserId(OrderRow order)
    {
        if (order.CreatedByUserId is Guid createdBy && createdBy != Guid.Empty)
        {
            return createdBy;
        }

        return order.UserId;
    }
}
