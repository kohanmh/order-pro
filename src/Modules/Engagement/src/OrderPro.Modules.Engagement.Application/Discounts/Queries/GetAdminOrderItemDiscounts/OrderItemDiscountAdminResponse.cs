namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

public sealed record OrderItemDiscountRef(Guid Id, string Name, string Code);

public sealed record OrderItemDiscountProductRef(Guid Id, string Name, Guid OrderItemId, int Quantity);

public sealed record OrderItemGetAdminDiscountsResponse(
    Guid Id,
    Guid OrderId,
    Guid DiscountUsageId,
    decimal Amount,
    decimal UnitPrice,
    DateTime CreatedAtUtc,
    OrderItemDiscountRef? Discount,
    OrderItemDiscountProductRef Product);

