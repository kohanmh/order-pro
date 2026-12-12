using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatuses;

public sealed record GetMobilePromotionStatusesQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<Guid> PromotionIds,
    Guid? CartId,
    string? CartRowVersion,
    string BearerToken,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : IQuery<IReadOnlyList<MobilePromotionStatusBatchItem>>;

public sealed record MobilePromotionStatusBatchItem(
    Guid PromotionId,
    MobilePromotionStatusResponse? Status,
    string? ErrorCode);
