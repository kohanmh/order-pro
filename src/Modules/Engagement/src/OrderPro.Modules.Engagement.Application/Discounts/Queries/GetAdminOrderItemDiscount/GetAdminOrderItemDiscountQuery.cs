using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscount;

public sealed record GetAdminOrderItemDiscountQuery(Guid Id) : IQuery<OrderItemDiscountAdminResponse>;
