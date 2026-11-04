using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

public sealed record GetAdminDiscountsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    DiscountCategory? Category = null,
    string AccessToken = "") : IQuery<PaginatedResult<DiscountAdminResponse>>;
