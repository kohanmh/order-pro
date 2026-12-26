using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

public sealed record GetMobilePromotionsQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    int Page,
    int PageSize,
    string SearchTerm = "")
    : IQuery<PaginatedResult<MobilePromotionResponse>>;
