using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionProducts;

public sealed record GetMobilePromotionProductsQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid PromotionId,
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<MobilePromotionProductsResponse>;

public sealed record MobilePromotionProductsResponse(
    Guid PromotionId,
    string Name,
    string Description,
    string Category,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    string DiscountType,
    decimal DiscountValue,
    PaginatedResult<MobilePromotionProductResponse> Products);
