using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

public sealed record GetMobilePromotionStatusQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid PromotionId,
    Guid? CartId,
    string? CartRowVersion,
    Guid? PaymentMethodId,
    IReadOnlyList<string> CouponCodes,
    IReadOnlyList<MobilePromotionStatusLineRequest> Lines)
    : IQuery<MobilePromotionStatusResponse>;
