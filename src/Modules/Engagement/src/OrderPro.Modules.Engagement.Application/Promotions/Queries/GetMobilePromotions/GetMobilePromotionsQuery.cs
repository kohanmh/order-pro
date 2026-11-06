using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;

public sealed record GetMobilePromotionsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<MobilePromotionResponse>>;

public sealed record MobilePromotionProductResponse(Guid Id, string Name);

public sealed record MobilePromotionResponse(
    Guid Id,
    string Name,
    string Category,
    string Description,
    DateTime? EndsAtUtc,
    bool EndingSoon,
    LadderProgressResponse? Progress,
    string DiscountType,
    decimal DiscountValue,
    decimal DiscountPercent,
    decimal DiscountAmount,
    bool IsExclusive,
    decimal MinimumPurchaseAmount,
    int MinimumQuantity,
    decimal MaximumDiscountAmount,
    int MaximumDiscountedQuantity,
    DateTime? StartsAtUtc,
    bool AutoApply,
    string AutoApplyNote,
    IReadOnlyList<MobilePromotionProductResponse> Products,
    IReadOnlyList<Guid> CategoryIds);
