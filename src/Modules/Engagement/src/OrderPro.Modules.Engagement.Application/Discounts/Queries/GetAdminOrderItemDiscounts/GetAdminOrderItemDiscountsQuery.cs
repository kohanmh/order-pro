using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

public sealed record GetAdminOrderItemDiscountsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    string AccessToken = "") : IQuery<PaginatedResult<OrderItemGetAdminDiscountsResponse>>;

