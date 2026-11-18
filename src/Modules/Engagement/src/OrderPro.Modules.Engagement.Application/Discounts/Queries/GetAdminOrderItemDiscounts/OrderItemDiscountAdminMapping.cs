using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

internal static class OrderItemDiscountAdminMapping
{
    public static OrderItemGetAdminDiscountsResponse Map(
        OrderItemDiscountRow row,
        IReadOnlyDictionary<Guid, OrderItemSnapshot> orderItems)
    {
        orderItems.TryGetValue(row.OrderItemId, out OrderItemSnapshot? item);

        return new OrderItemGetAdminDiscountsResponse(
            row.Id,
            row.OrderId,
            row.DiscountUsageId,
            row.Amount,
            item?.UnitPrice ?? 0,
            row.CreatedAtUtc,
            row.DiscountId is Guid discountId
                ? new OrderItemDiscountRef(
                    discountId,
                    row.DiscountName ?? string.Empty,
                    row.DiscountCode ?? string.Empty)
                : null,
            new OrderItemDiscountProductRef(
                item?.ProductId ?? Guid.Empty,
                item?.Name ?? string.Empty,
                row.OrderItemId,
                item?.Quantity ?? 0));
    }
}

internal sealed record OrderItemDiscountRow(
    Guid Id,
    Guid OrderItemId,
    Guid OrderId,
    Guid DiscountUsageId,
    decimal Amount,
    DateTime CreatedAtUtc,
    Guid? DiscountId,
    string? DiscountName,
    string? DiscountCode);

