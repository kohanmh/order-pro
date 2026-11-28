using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

public sealed record GetMobilePromotionsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<MobilePromotionResponse>>;