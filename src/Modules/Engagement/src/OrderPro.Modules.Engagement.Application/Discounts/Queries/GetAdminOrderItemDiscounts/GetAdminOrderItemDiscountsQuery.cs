using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

public sealed record GetAdminOrderItemDiscountsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<OrderItemDiscountAdminResponse>>;

public sealed record OrderItemDiscountAdminResponse(
    Guid Id,
    Guid OrderItemId,
    Guid OrderId,
    Guid? PromotionId,
    Guid? DiscountId,
    Guid DiscountUsageId,
    decimal Amount,
    DateTime CreatedAtUtc,
    string? DiscountCode = null,
    string? DiscountName = null);
